using Messaging;
using ServiceBus.IntegrationTests.Infrastructure;
using Xunit.Abstractions;

namespace ServiceBus.IntegrationTests;

/// <summary>
/// The subscription filters in servicebus-config.json, as the emulator applies them: every event type reaches exactly
/// the subscription meant for it, and a message with no known event type reaches none.
/// </summary>
[Collection(ServiceBusCollection.Name)]
[Trait("Category", "ServiceBusIntegration")]
public class RoutingTests(ServiceBusFixture bus, ITestOutputHelper output) : ServiceBusTest(bus, output)
{
  public static TheoryData<string, string> Routes => new()
  {
    { ServiceBusPublisher.EventTypes.CreateSubscription, Topology.Apim },
    { ServiceBusPublisher.EventTypes.CreateEntraIdAccess, Topology.EntraId },
    { ServiceBusPublisher.EventTypes.RegisterPartnerTags, Topology.KeyVault },
    { ServiceBusPublisher.EventTypes.StepCompleted, Topology.Portal },
    { ServiceBusPublisher.EventTypes.StepFailed, Topology.Portal },
    { ServiceBusPublisher.EventTypes.OrderCompleted, Topology.Notification },
    { ServiceBusPublisher.EventTypes.OrderFailed, Topology.Notification }
  };

  [ServiceBusTheory]
  [MemberData(nameof(Routes))]
  public async Task EventType_ReachesItsSubscriptionAndNoOther(string eventType, string subscription)
  {
    var orderId = Guid.NewGuid();
    var messageId = $"{orderId}-{eventType}";

    await Bus.Publisher.PublishAsync(eventType, new { OrderId = orderId }, messageId);

    var received = Assert.Single(await Bus.WaitForAsync(subscription, orderId));
    Assert.Equal(eventType, ServiceBusFixture.EventTypeOf(received));
    Assert.Equal(messageId, received.MessageId);
    Assert.Equal("application/json", received.ContentType);
    // EventType is the only application property the publisher sets.
    Assert.Equal(ServiceBusPublisher.MessageProperties.EventType, Assert.Single(received.ApplicationProperties.Keys));

    // The message has been routed once it is on its own subscription, so a short wait on the others is enough.
    await Task.WhenAll(Topology.AllSubscriptions.Select(s => Bus.AssertNoneAsync(s, orderId)));
  }

  [ServiceBusFact]
  public async Task UnknownEventType_ReachesNoSubscription()
  {
    // The worker consumers dead-letter an unknown EventType, but the correlation filters drop such a message at the
    // topic, so it never reaches them. This test pins that down.
    var orderId = Guid.NewGuid();
    await Bus.Publisher.PublishAsync("SomethingElse", new { OrderId = orderId }, $"{orderId}-unknown");

    await AssertRoutedNowhereAsync(orderId);
  }

  [ServiceBusFact]
  public async Task MissingEventType_ReachesNoSubscription()
  {
    var orderId = Guid.NewGuid();
    await Bus.SendRawAsync(BinaryData.FromObjectAsJson(new { OrderId = orderId }), eventType: null,
      $"{orderId}-no-event-type");

    await AssertRoutedNowhereAsync(orderId);
  }

  // Sends a known message after the one under test. The topic routes messages in order, so once the marker is on its
  // subscription the message before it has been routed too, and the absence checks cannot pass just by being early.
  private async Task AssertRoutedNowhereAsync(Guid orderId)
  {
    await Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateSubscription, new { OrderId = orderId },
      $"{orderId}-marker");

    var marker = Assert.Single(await Bus.WaitForAsync(Topology.Apim, orderId));
    Assert.Equal($"{orderId}-marker", marker.MessageId);

    await Task.WhenAll(Topology.AllSubscriptions.Select(s => Bus.AssertNoneAsync(s, orderId)));
  }
}
