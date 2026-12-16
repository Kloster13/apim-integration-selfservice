using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Contracts.RepositoryContracts;
using Entities;
using Entities.Enums;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Microsoft.Extensions.DependencyInjection;
using PortalBackend.Tests.IntegrationTests.Infrastructure;
using PortalBackend.Tests.TestData;
using PortalWebApi.BackgroundServices;
using ServiceBus.IntegrationTests.Infrastructure;
using Services;
using Xunit.Abstractions;

namespace ServiceBus.IntegrationTests;

/// <summary>
/// The portal's real <see cref="OrderUpdatedConsumer"/> and <see cref="OrderUpdatedHandler"/> on the Postgres test
/// tables: a worker's reply on the topic updates the order and publishes the next command or the order's end event.
/// </summary>
[Collection(ServiceBusCollection.Name)]
[Trait("Category", "ServiceBusIntegration")]
public class PortalRoundTripTests(ServiceBusFixture bus, ITestOutputHelper output) : ServiceBusTest(bus, output)
{
  private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

  private DatabaseFixture db = null!;

  public override async Task InitializeAsync()
  {
    await base.InitializeAsync();
    if (TestEnvironment.ServiceBusUnavailableReason is not null || TestEnvironment.PostgresUnavailableReason is not null)
      return; // the tests are skipped; xUnit still runs this

    db = await Bus.GetDatabaseAsync();
    await db.ResetAsync();
    await db.SeedAsync();
  }

  [ServiceBusDatabaseFact]
  public async Task ApimStepCompleted_CompletesTheStep_AndSendsCreateEntraIdAccess()
  {
    var order = await SaveOrderAsync(OrderStatus.InProgress,
      [StepStatus.InProgress, StepStatus.Received, StepStatus.Received]);
    await PublishApimCompletedAsync(order.Id);

    var host = await StartAsync(TestHosts.Portal(Logs, db));

    var command = Assert.Single(await Bus.WaitForAsync(Topology.EntraId, order.Id));
    Assert.Equal(ServiceBusPublisher.EventTypes.CreateEntraIdAccess, ServiceBusFixture.EventTypeOf(command));
    Assert.Equal($"{order.Id}-{ServiceBusPublisher.EventTypes.CreateEntraIdAccess}", command.MessageId);
    var body = command.Body.ToObjectFromJson<CreateEntraIdAccess>();
    Assert.Equal(new CreateEntraIdAccess(order.Id, TestHosts.IntegrationName, Replies.RequestedBy), body);

    await host.StopAsync();

    var saved = await LoadAsync(order.Id);
    Assert.Equal(OrderStatus.InProgress, saved.Status);
    var apim = saved.Step(OrderStepCatalog.Apim);
    Assert.Equal(StepStatus.Completed, apim.Status);
    var result = JsonSerializer.Deserialize<ApimStepResult>(apim.Result!, ResultJsonOptions)!;
    Assert.Equal(TestOrders.SubscriptionName, Assert.Single(result.Results).ApimSubscriptionName);
    Assert.Equal(StepStatus.InProgress, saved.Step(OrderStepCatalog.EntraId).Status);
    Assert.Equal(StepStatus.Received, saved.Step(OrderStepCatalog.KeyVault).Status);

    await Bus.AssertSettledAsync(Topology.Portal, order.Id);
    await Bus.AssertNoneAsync(Topology.EntraId, order.Id); // one command
    await Bus.AssertNoneAsync(Topology.Notification, order.Id);
  }

  [ServiceBusDatabaseFact]
  public async Task LastStepCompleted_CompletesTheOrder_AndSendsOrderCompleted()
  {
    var order = await SaveOrderAsync(OrderStatus.InProgress,
      [StepStatus.Completed, StepStatus.Completed, StepStatus.InProgress]);
    await Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepCompleted,
      new OrderStepUpdated(order.Id, Replies.RequestedBy, OrderStepCatalog.KeyVault, Succeeded: true,
        Result: JsonSerializer.SerializeToElement(
          new KeyVaultStepResult([new KeyVaultResult(ApimEnvironmentName.SB, TestOrders.SubscriptionName, [])]),
          ResultJsonOptions)));

    var host = await StartAsync(TestHosts.Portal(Logs, db));

    var completed = Assert.Single(await Bus.WaitForAsync(Topology.Notification, order.Id));
    Assert.Equal(ServiceBusPublisher.EventTypes.OrderCompleted, ServiceBusFixture.EventTypeOf(completed));
    Assert.Equal($"{order.Id}-{ServiceBusPublisher.EventTypes.OrderCompleted}", completed.MessageId);
    Assert.Equal(new OrderCompletedMessage(order.Id, Replies.RequestedBy, TestHosts.IntegrationName),
      completed.Body.ToObjectFromJson<OrderCompletedMessage>());

    await host.StopAsync();

    var saved = await LoadAsync(order.Id);
    Assert.Equal(OrderStatus.Completed, saved.Status);
    Assert.All(saved.Steps, s => Assert.Equal(StepStatus.Completed, s.Status));

    await Bus.AssertSettledAsync(Topology.Portal, order.Id);
    await Bus.AssertNoneAsync(Topology.Notification, order.Id);
  }

  [ServiceBusDatabaseFact]
  public async Task SameApimStepCompletedTwice_IsAReplay_SameCommandAgainAndNoSecondStateChange()
  {
    // OrderService.Replay: the step is already Completed, the next step is InProgress and the order is InProgress, so
    // the outcome is Advanced again. Nothing is saved, and CreateEntraIdAccess is published again with the same
    // MessageId. Duplicate detection is off, so the Entra ID subscription gets it twice.
    var order = await SaveOrderAsync(OrderStatus.InProgress,
      [StepStatus.InProgress, StepStatus.Received, StepStatus.Received]);
    var replyMessageId = Guid.NewGuid().ToString(); // the same delivery twice: same body, same MessageId
    await PublishApimCompletedAsync(order.Id, replyMessageId);

    var host = await StartAsync(TestHosts.Portal(Logs, db));

    var first = Assert.Single(await Bus.WaitForAsync(Topology.EntraId, order.Id));
    var afterFirst = Snapshot(await LoadAsync(order.Id));

    await PublishApimCompletedAsync(order.Id, replyMessageId);

    var second = Assert.Single(await Bus.WaitForAsync(Topology.EntraId, order.Id));
    Assert.Equal(first.MessageId, second.MessageId);
    Assert.Equal($"{order.Id}-{ServiceBusPublisher.EventTypes.CreateEntraIdAccess}", second.MessageId);
    Assert.Equal(first.Body.ToString(), second.Body.ToString());

    await host.StopAsync();

    // Not advanced twice: no step or order changed, timestamps included.
    Assert.Equal(afterFirst, Snapshot(await LoadAsync(order.Id)));
    Assert.Equal(StepStatus.InProgress, (await LoadAsync(order.Id)).Step(OrderStepCatalog.EntraId).Status);

    await Bus.AssertSettledAsync(Topology.Portal, order.Id);
    await Bus.AssertNoneAsync(Topology.EntraId, order.Id);
    await Bus.AssertNoneAsync(Topology.KeyVault, order.Id);
    await Bus.AssertNoneAsync(Topology.Notification, order.Id);
  }

  [ServiceBusDatabaseFact]
  public async Task ApimStepCompletedAfterTheOrderMovedOn_IsIgnored_AndCompleted()
  {
    // Replay again, but Entra ID has finished since: the outcome is Ignored and nothing is published.
    var order = await SaveOrderAsync(OrderStatus.InProgress,
      [StepStatus.Completed, StepStatus.Completed, StepStatus.InProgress]);
    var before = Snapshot(await LoadAsync(order.Id));
    await PublishApimCompletedAsync(order.Id);

    var host = await StartAsync(TestHosts.Portal(Logs, db));

    await WaitForLogAsync(e => e.Category == typeof(OrderUpdatedHandler).FullName
                               && e.Message.StartsWith("Ignored update")
                               && e.State.Any(kv => kv.Key == "OrderId" && Equals(kv.Value, order.Id)));
    await host.StopAsync();

    Assert.Equal(before, Snapshot(await LoadAsync(order.Id)));
    await Bus.AssertSettledAsync(Topology.Portal, order.Id);
    await Task.WhenAll(
      Bus.AssertNoneAsync(Topology.EntraId, order.Id),
      Bus.AssertNoneAsync(Topology.KeyVault, order.Id),
      Bus.AssertNoneAsync(Topology.Notification, order.Id));
  }

  [ServiceBusDatabaseFact]
  public async Task ReplyForAnUnknownOrder_IsRetried_ThenDeadLettered()
  {
    // OrderUpdatedConsumer settles nothing itself on an error: the NotFoundException escapes, the processor abandons
    // the message, and after the last delivery the broker dead-letters it.
    var unknownOrderId = Guid.NewGuid();
    await PublishApimCompletedAsync(unknownOrderId);

    var host = await StartAsync(TestHosts.Portal(Logs, db));

    var deadLettered = Assert.Single(await Bus.WaitForAsync(Topology.Portal, unknownOrderId,
      subQueue: SubQueue.DeadLetter, timeout: TimeSpan.FromSeconds(60)));
    Assert.Equal("MaxDeliveryCountExceeded", deadLettered.DeadLetterReason);

    await host.StopAsync();
    Assert.Empty(await Bus.PeekAsync(Topology.Portal, unknownOrderId));
    await Bus.AssertNoneAsync(Topology.EntraId, unknownOrderId);
  }

  // What the APIM worker publishes on success. Workers leave the MessageId to the publisher (a new GUID).
  private Task PublishApimCompletedAsync(Guid orderId, string? messageId = null) =>
    Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepCompleted,
      new OrderStepUpdated(orderId, Replies.RequestedBy, OrderStepCatalog.Apim, Succeeded: true,
        Result: JsonSerializer.SerializeToElement(
          new ApimStepResult([new ApimSubscriptionResult(ApimEnvironmentName.SB, TestOrders.SubscriptionName,
            "Acme Logistics", "product-sb")]),
          ResultJsonOptions)),
      messageId);

  private async Task<Order> SaveOrderAsync(OrderStatus status, StepStatus[] steps)
  {
    var order = DbOrders.New(status, steps, requestedBy: Replies.RequestedBy);
    await using var services = db.CreateServices(new PublisherSpy().Object);
    await using var scope = services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<IOrderRepository>().CreateOrderAsync(order, CancellationToken.None);
    await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    return order;
  }

  private async Task<Order> LoadAsync(Guid orderId)
  {
    await using var services = db.CreateServices(new PublisherSpy().Object);
    await using var scope = services.CreateAsyncScope();
    return await scope.ServiceProvider.GetRequiredService<IOrderRepository>().GetWithStepsAsync(orderId)
           ?? throw new InvalidOperationException($"Order {orderId} is not in the database.");
  }

  private static string Snapshot(Order order) =>
    $"{order.Status}|" + string.Join("|", order.Steps.OrderBy(s => s.StepOrder).Select(s =>
      $"{s.ServiceName}:{s.Status}:{s.UpdatedAt.UtcTicks}:{s.Result}:{s.ErrorCode}:{s.UserMessage}"));
}
