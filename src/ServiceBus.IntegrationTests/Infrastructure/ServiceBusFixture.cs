using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Messaging;
using Messaging.Contracts;
using Messaging.ServiceBusUtils;
using Microsoft.Extensions.Options;
using PortalBackend.Tests.IntegrationTests.Infrastructure;

namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>
/// All Service Bus tests share one emulator, so they run one at a time in this collection, after every other test.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ServiceBusCollection : ICollectionFixture<ServiceBusFixture>
{
  public const string Name = "ServiceBus";
}

/// <summary>
/// The test side of the emulator: a client to send, receive, peek and drain with, and the Postgres test tables, which
/// are only created when a test needs them.
/// </summary>
public sealed class ServiceBusFixture : IAsyncLifetime
{
  /// <summary>How long a test waits for a message it expects.</summary>
  public static readonly TimeSpan ArrivalTimeout = TimeSpan.FromSeconds(20);

  /// <summary>How long a test listens before it concludes that a message did not come.</summary>
  public static readonly TimeSpan AbsenceWait = TimeSpan.FromSeconds(2);

  private readonly SemaphoreSlim databaseGate = new(1, 1);
  private DatabaseFixture? database;
  private ServiceBusSender? sender;

  /// <summary>The client the test itself uses. Every host under test gets its own client, as in production.</summary>
  public ServiceBusClient Client { get; } = new(TestEnvironment.ServiceBusConnectionString);

  /// <summary>The real publisher, on the test's client.</summary>
  public IOrderMessagePublisher Publisher { get; private set; } = null!;

  public Task InitializeAsync()
  {
    var options = Options.Create(new ServiceBusOptions
    {
      ConnectionString = TestEnvironment.ServiceBusConnectionString,
      Topics = { [Topology.Topic] = new TopicOptions { Name = Topology.Topic } }
    });
    Publisher = new ServiceBusPublisher(Client, options);
    sender = Client.CreateSender(Topology.Topic);
    return Task.CompletedTask;
  }

  public async Task DisposeAsync()
  {
    if (database is not null)
      await database.DisposeAsync();
    if (sender is not null)
      await sender.DisposeAsync();
    await Client.DisposeAsync();
  }

  /// <summary>The Postgres test tables, created on first use and dropped when the run ends.</summary>
  public async Task<DatabaseFixture> GetDatabaseAsync()
  {
    await databaseGate.WaitAsync();
    try
    {
      if (database is null)
      {
        var created = new DatabaseFixture();
        await created.InitializeAsync();
        database = created;
      }

      return database;
    }
    finally
    {
      databaseGate.Release();
    }
  }

  /// <summary>
  /// Sends a message as it is, without <see cref="ServiceBusPublisher"/>: for bodies and event types the publisher
  /// would never produce.
  /// </summary>
  public Task SendRawAsync(BinaryData body, string? eventType, string messageId)
  {
    var message = new ServiceBusMessage(body) { ContentType = "application/json", MessageId = messageId };
    if (eventType is not null)
      message.ApplicationProperties[ServiceBusPublisher.MessageProperties.EventType] = eventType;
    return sender!.SendMessageAsync(message);
  }

  /// <summary>
  /// Empties every subscription and its dead-letter queue, so a test never sees what an earlier one left. Messages that
  /// are locked by a consumer that is gone come back when their lock runs out (2 minutes); the tests match messages by
  /// order id, so such a leftover cannot be mistaken for the test's own.
  /// </summary>
  public Task DrainAllAsync() => Task.WhenAll(Topology.AllSubscriptions.SelectMany(s => new[]
  {
    DrainAsync(s, SubQueue.None), DrainAsync(s, SubQueue.DeadLetter)
  }));

  private async Task DrainAsync(string subscription, SubQueue subQueue)
  {
    await using var receiver = Client.CreateReceiver(Topology.Topic, subscription,
      new ServiceBusReceiverOptions { ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete, SubQueue = subQueue });

    // Bounded: a subscription that keeps filling up would otherwise keep the drain going forever.
    for (var i = 0; i < 50; i++)
    {
      var batch = await receiver.ReceiveMessagesAsync(100, TimeSpan.FromMilliseconds(500));
      if (batch.Count == 0)
        return;
    }
  }

  /// <summary>
  /// Receives (and removes) messages for the order until <paramref name="count"/> have arrived, or fails the test when
  /// <see cref="ArrivalTimeout"/> runs out. Messages for other orders are removed and ignored.
  /// </summary>
  public async Task<IReadOnlyList<ServiceBusReceivedMessage>> WaitForAsync(string subscription, Guid orderId,
    int count = 1, SubQueue subQueue = SubQueue.None, TimeSpan? timeout = null)
  {
    var found = await ReceiveForAsync(subscription, orderId, count, timeout ?? ArrivalTimeout, subQueue);
    if (found.Count < count)
      Assert.Fail($"Expected {count} message(s) for order {orderId} on {Describe(subscription, subQueue)} within " +
                  $"{(timeout ?? ArrivalTimeout).TotalSeconds}s, got {found.Count}: " +
                  string.Join(", ", found.Select(EventTypeOf)));
    return found;
  }

  /// <summary>Listens for <see cref="AbsenceWait"/> and fails the test if a message for the order arrives.</summary>
  public async Task AssertNoneAsync(string subscription, Guid orderId, SubQueue subQueue = SubQueue.None,
    TimeSpan? wait = null)
  {
    var found = await ReceiveForAsync(subscription, orderId, int.MaxValue, wait ?? AbsenceWait, subQueue);
    Assert.True(found.Count == 0,
      $"Expected no message for order {orderId} on {Describe(subscription, subQueue)}, got: " +
      string.Join(", ", found.Select(EventTypeOf)));
  }

  /// <summary>
  /// The messages for the order that are still on the subscription, locked or not, without removing them. Stop the host
  /// first: a consumer that is still running may be just about to settle.
  /// </summary>
  public async Task<IReadOnlyList<ServiceBusReceivedMessage>> PeekAsync(string subscription, Guid orderId,
    SubQueue subQueue = SubQueue.None)
  {
    await using var receiver = Client.CreateReceiver(Topology.Topic, subscription,
      new ServiceBusReceiverOptions { SubQueue = subQueue });
    var peeked = await receiver.PeekMessagesAsync(250);
    return peeked.Where(m => IsFor(m, orderId)).ToList();
  }

  /// <summary>Fails the test if the subscription or its dead-letter queue still holds a message for the order.</summary>
  public async Task AssertSettledAsync(string subscription, Guid orderId)
  {
    Assert.Empty(await PeekAsync(subscription, orderId));
    Assert.Empty(await PeekAsync(subscription, orderId, SubQueue.DeadLetter));
  }

  private async Task<List<ServiceBusReceivedMessage>> ReceiveForAsync(string subscription, Guid orderId, int count,
    TimeSpan timeout, SubQueue subQueue)
  {
    await using var receiver = Client.CreateReceiver(Topology.Topic, subscription,
      new ServiceBusReceiverOptions { ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete, SubQueue = subQueue });

    var found = new List<ServiceBusReceivedMessage>();
    var deadline = DateTimeOffset.UtcNow + timeout;
    while (found.Count < count)
    {
      var left = deadline - DateTimeOffset.UtcNow;
      if (left <= TimeSpan.Zero)
        break;

      var wait = left < TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1);
      var batch = await receiver.ReceiveMessagesAsync(Math.Min(100, Math.Max(1, count - found.Count)), wait);
      found.AddRange(batch.Where(m => IsFor(m, orderId)));
    }

    return found;
  }

  /// <summary>
  /// Whether the message belongs to the order: the body has its orderId, or, for bodies that are not JSON, the
  /// MessageId starts with it.
  /// </summary>
  public static bool IsFor(ServiceBusReceivedMessage message, Guid orderId) =>
    OrderIdOf(message) == orderId
    || message.MessageId.StartsWith(orderId.ToString(), StringComparison.OrdinalIgnoreCase);

  // The publisher uses BinaryData.FromObjectAsJson without options, so the envelope has PascalCase names ("OrderId").
  // The match ignores case, so it does not depend on that.
  public static Guid? OrderIdOf(ServiceBusReceivedMessage message)
  {
    try
    {
      using var json = JsonDocument.Parse(message.Body.ToMemory());
      if (json.RootElement.ValueKind != JsonValueKind.Object)
        return null;

      foreach (var property in json.RootElement.EnumerateObject())
      {
        if (string.Equals(property.Name, "orderId", StringComparison.OrdinalIgnoreCase)
            && property.Value.ValueKind == JsonValueKind.String && property.Value.TryGetGuid(out var guid))
          return guid;
      }

      return null;
    }
    catch (JsonException)
    {
      return null;
    }
  }

  public static string? EventTypeOf(ServiceBusReceivedMessage message) =>
    message.ApplicationProperties.TryGetValue(ServiceBusPublisher.MessageProperties.EventType, out var type)
      ? type as string
      : null;

  private static string Describe(string subscription, SubQueue subQueue) =>
    subQueue == SubQueue.DeadLetter ? $"{subscription}/$DeadLetterQueue" : subscription;
}
