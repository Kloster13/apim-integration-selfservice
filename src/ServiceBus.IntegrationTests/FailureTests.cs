using System.Net;
using apim_service;
using Azure.Messaging.ServiceBus;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Moq;
using ServiceBus.IntegrationTests.Infrastructure;
using Xunit.Abstractions;
using KeyVaultClient = key_vault_service_worker.Clients.IKeyVaultClient;

namespace ServiceBus.IntegrationTests;

/// <summary>
/// How the workers settle messages when something goes wrong: abandon and redelivery on a temporary error, StepFailed
/// on the last delivery or on a permanent error, and the dead-letter queue for a body that cannot be read.
/// </summary>
[Collection(ServiceBusCollection.Name)]
[Trait("Category", "ServiceBusIntegration")]
public class FailureTests(ServiceBusFixture bus, ITestOutputHelper output) : ServiceBusTest(bus, output)
{
  /// <summary>MaxDeliveryCount of every subscription in servicebus-config.json, and the workers' default.</summary>
  private const int MaxDeliveryCount = 5;

  private const string SubscriptionName = "3PL-AcmeLogistics";
  private const string SbService = "apim-sb";

  /// <summary>Redelivery after abandon is immediate, but five deliveries take longer than one.</summary>
  private static readonly TimeSpan RedeliveryTimeout = TimeSpan.FromSeconds(60);

  private static HttpRequestException ServiceUnavailable() =>
    new("Service unavailable", null, HttpStatusCode.ServiceUnavailable);

  private Task PublishCreateSubscriptionAsync(Guid orderId, DateTimeOffset orderCreatedAt) =>
    Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateSubscription,
      new CreateSubscriptionMessage(orderId, TestHosts.IntegrationName, "Acme Logistics", [ApimEnvironmentName.SB],
        Replies.RequestedBy, orderCreatedAt),
      $"{orderId}-{ServiceBusPublisher.EventTypes.CreateSubscription}");

  private IReadOnlyList<int> RetriedDeliveries() =>
    Logs.Values<SubscriptionHandler>("Delivery").Select(Convert.ToInt32).ToList();

  [ServiceBusFact]
  public async Task TransientErrorOnEveryDelivery_IsRedeliveredAndRolledBack_ThenStepFailedOnTheLast()
  {
    var orderId = Guid.NewGuid();
    var apim = new FakeApim { FailGetPrimaryKey = ServiceUnavailable }; // after the subscription is created
    await PublishCreateSubscriptionAsync(orderId, DateTimeOffset.UtcNow);

    var host = await StartAsync(TestHosts.Apim(Logs, apim.Azure.Object, apim.KeyVault.Object));

    var reply = Replies.Failed(Assert.Single(
      await Bus.WaitForAsync(Topology.Portal, orderId, timeout: RedeliveryTimeout)));
    Assert.False(reply.Succeeded);
    Assert.Equal("apim-service", reply.ServiceName);
    Assert.Equal(StepErrorCodes.TemporaryFailure, reply.ErrorCode);
    Assert.Equal(StepErrorMessages.TemporaryFailure, reply.UserMessage);
    Assert.Null(reply.Result);

    await host.StopAsync();

    // Deliveries 1 to 4 were abandoned with the DeliveryCount Service Bus reported; the 5th published StepFailed.
    Assert.Equal(Enumerable.Range(1, MaxDeliveryCount - 1), RetriedDeliveries());
    // Every delivery created the subscription and rolled it back.
    apim.Azure.Verify(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), SbService, It.IsAny<string>(),
      SubscriptionName), Times.Exactly(MaxDeliveryCount));
    apim.Azure.Verify(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), SbService, SubscriptionName),
      Times.Exactly(MaxDeliveryCount));
    Assert.Empty(apim.Subscriptions);

    // The last delivery was completed, not dead-lettered, and there was only the one reply.
    await Bus.AssertSettledAsync(Topology.Apim, orderId);
    await Bus.AssertNoneAsync(Topology.Portal, orderId);
  }

  [ServiceBusFact]
  public async Task TransientErrorOnFirstDeliveryOnly_GivesOneStepCompletedAndNoStepFailed()
  {
    var orderId = Guid.NewGuid();
    var calls = 0;
    var apim = new FakeApim { FailGetPrimaryKey = () => Interlocked.Increment(ref calls) == 1 ? ServiceUnavailable() : null };
    await PublishCreateSubscriptionAsync(orderId, DateTimeOffset.UtcNow);

    var host = await StartAsync(TestHosts.Apim(Logs, apim.Azure.Object, apim.KeyVault.Object));

    var reply = Replies.Completed(Assert.Single(
      await Bus.WaitForAsync(Topology.Portal, orderId, timeout: RedeliveryTimeout)));
    Assert.True(reply.Succeeded);

    await host.StopAsync();

    Assert.Equal(new[] { 1 }, RetriedDeliveries());
    // Created, rolled back, created again on the second delivery.
    apim.Azure.Verify(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), SbService, It.IsAny<string>(),
      SubscriptionName), Times.Exactly(2));
    apim.Azure.Verify(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), SbService, SubscriptionName),
      Times.Once);
    Assert.Single(apim.Subscriptions);

    await Bus.AssertSettledAsync(Topology.Apim, orderId);
    await Bus.AssertNoneAsync(Topology.Portal, orderId); // no StepFailed, no second StepCompleted
  }

  [ServiceBusFact]
  public async Task PermanentError_SubscriptionFromBeforeTheOrder_GivesImmediateAlreadyExistsWithoutRedelivery()
  {
    var orderId = Guid.NewGuid();
    var orderCreatedAt = DateTimeOffset.UtcNow;
    var apim = new FakeApim();
    apim.AddExisting(SbService, SubscriptionName, TestHosts.ProductId(ApimEnvironmentName.SB),
      createdDate: orderCreatedAt.AddDays(-30));
    await PublishCreateSubscriptionAsync(orderId, orderCreatedAt);

    var host = await StartAsync(TestHosts.Apim(Logs, apim.Azure.Object, apim.KeyVault.Object));

    var reply = Replies.Failed(Assert.Single(await Bus.WaitForAsync(Topology.Portal, orderId)));
    Assert.Equal(StepErrorCodes.AlreadyExists, reply.ErrorCode);
    Assert.Equal(StepErrorMessages.AlreadyExists, reply.UserMessage);

    await host.StopAsync();

    Assert.Empty(RetriedDeliveries());
    apim.Azure.Verify(a => a.GetSubscription(It.IsAny<string>(), It.IsAny<string>(), SbService, SubscriptionName),
      Times.Once); // one delivery only
    apim.Azure.Verify(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    apim.Azure.Verify(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>()), Times.Never); // someone else's subscription is left alone

    await Bus.AssertSettledAsync(Topology.Apim, orderId);
    await Bus.AssertNoneAsync(Topology.Portal, orderId);
  }

  public static TheoryData<string, string, string> UnreadableBodies => new()
  {
    // A JSON null reads as a null message, which the consumers dead-letter themselves.
    { "apim", "null", "InvalidPayload" },
    { "key-vault", "null", "InvalidPayload" },
    { "notification", "null", "InvalidPayload" },
    // Entra ID throws on a null message instead. The processor abandons it, and after the last delivery the broker
    // dead-letters it.
    { "entra-id", "null", "MaxDeliveryCountExceeded" },
    // Text that is not JSON makes ToObjectFromJson throw in every consumer, with the same result.
    { "apim", "not-json", "MaxDeliveryCountExceeded" },
    { "key-vault", "not-json", "MaxDeliveryCountExceeded" },
    { "notification", "not-json", "MaxDeliveryCountExceeded" },
    { "entra-id", "not-json", "MaxDeliveryCountExceeded" }
  };

  [ServiceBusTheory]
  [MemberData(nameof(UnreadableBodies))]
  public async Task UnreadableBody_EndsInTheWorkersDeadLetterQueue(string worker, string body, string expectedReason)
  {
    var orderId = Guid.NewGuid();
    var messageId = $"{orderId}-unreadable"; // the body has no order id, so the test finds it by MessageId

    var (subscription, eventType, builder) = worker switch
    {
      "apim" => (Topology.Apim, ServiceBusPublisher.EventTypes.CreateSubscription,
        TestHosts.Apim(Logs, new FakeApim().Azure.Object, new FakeApim().KeyVault.Object)),
      "key-vault" => (Topology.KeyVault, ServiceBusPublisher.EventTypes.RegisterPartnerTags,
        TestHosts.KeyVault(Logs, new Mock<KeyVaultClient>().Object)),
      "entra-id" => (Topology.EntraId, ServiceBusPublisher.EventTypes.CreateEntraIdAccess, TestHosts.EntraId(Logs)),
      "notification" => (Topology.Notification, ServiceBusPublisher.EventTypes.OrderCompleted,
        TestHosts.Notification(Logs)),
      _ => throw new ArgumentOutOfRangeException(nameof(worker), worker, null)
    };

    await Bus.SendRawAsync(BinaryData.FromString(body == "null" ? "null" : "this is not json"), eventType, messageId);

    var host = await StartAsync(builder);

    var deadLettered = Assert.Single(await Bus.WaitForAsync(subscription, orderId, subQueue: SubQueue.DeadLetter,
      timeout: RedeliveryTimeout));
    Assert.Equal(messageId, deadLettered.MessageId);
    Assert.Equal(expectedReason, deadLettered.DeadLetterReason);

    await host.StopAsync();
    Assert.Empty(await Bus.PeekAsync(subscription, orderId));
    await Bus.AssertNoneAsync(Topology.Portal, orderId);
  }
}
