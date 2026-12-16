using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Moq;
using ServiceBus.IntegrationTests.Infrastructure;
using Xunit.Abstractions;

namespace ServiceBus.IntegrationTests;

/// <summary>
/// Duplicate detection is off, so the same command can arrive twice. The APIM worker must recognise the subscription
/// it created on the first delivery as its own. (The portal's side of this is in PortalRoundTripTests.)
/// </summary>
[Collection(ServiceBusCollection.Name)]
[Trait("Category", "ServiceBusIntegration")]
public class DuplicateDeliveryTests(ServiceBusFixture bus, ITestOutputHelper output) : ServiceBusTest(bus, output)
{
  private const string SubscriptionName = "3PL-AcmeLogistics";
  private const string SbService = "apim-sb";

  [ServiceBusFact]
  public async Task Apim_SameCreateSubscriptionTwice_CreatesOnceAndRepliesStepCompletedTwice()
  {
    var orderId = Guid.NewGuid();
    var apim = new FakeApim(); // the second delivery sees the subscription the first one created, created just now
    var message = new CreateSubscriptionMessage(orderId, TestHosts.IntegrationName, "Acme Logistics",
      [ApimEnvironmentName.SB], Replies.RequestedBy, OrderCreatedAt: DateTimeOffset.UtcNow);
    var messageId = $"{orderId}-{ServiceBusPublisher.EventTypes.CreateSubscription}";

    // Exactly what the portal sends when it publishes the command again (OrderService.Replay or the dispatch retry).
    await Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateSubscription, message, messageId);
    await Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateSubscription, message, messageId);

    var host = await StartAsync(TestHosts.Apim(Logs, apim.Azure.Object, apim.KeyVault.Object));

    var replies = (await Bus.WaitForAsync(Topology.Portal, orderId, count: 2)).Select(Replies.Completed).ToList();
    Assert.All(replies, r => Assert.True(r.Succeeded));

    // Both replies describe the same subscription.
    var results = replies.Select(r => Assert.Single(Replies.Result<ApimStepResult>(r).Results)).ToList();
    Assert.Equal(results[0], results[1]);
    Assert.Equal(SubscriptionName, results[0].ApimSubscriptionName);

    await host.StopAsync();

    apim.Azure.Verify(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), SbService, It.IsAny<string>(),
      SubscriptionName), Times.Once);
    apim.Azure.Verify(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>()), Times.Never);
    // The key is saved on both deliveries, in case the first one stopped before it.
    apim.KeyVault.Verify(k => k.SetSecretAsync(TestHosts.VaultUri(ApimEnvironmentName.SB), $"{SubscriptionName}-SB",
      FakeApim.PrimaryKey, It.IsAny<IReadOnlyDictionary<string, string>>()), Times.Exactly(2));

    await Bus.AssertSettledAsync(Topology.Apim, orderId);
    await Bus.AssertNoneAsync(Topology.Portal, orderId); // no StepFailed (ALREADY_EXISTS) on the second delivery
  }
}
