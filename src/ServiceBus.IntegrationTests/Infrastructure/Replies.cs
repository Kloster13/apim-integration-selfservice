using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Messaging;
using Messaging.Dtos.ServiceBusMessages;

namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>Reads messages the way their consumers do.</summary>
public static class Replies
{
  private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

  public const string RequestedBy = "user@example.com";

  /// <summary>Asserts the message is a StepCompleted or StepFailed and reads it as OrderUpdatedConsumer does.</summary>
  public static OrderStepUpdated StepUpdate(ServiceBusReceivedMessage message, string expectedEventType)
  {
    Assert.Equal(expectedEventType, ServiceBusFixture.EventTypeOf(message));
    var update = message.Body.ToObjectFromJson<OrderStepUpdated>();
    Assert.NotNull(update);
    return update;
  }

  public static OrderStepUpdated Completed(ServiceBusReceivedMessage message) =>
    StepUpdate(message, ServiceBusPublisher.EventTypes.StepCompleted);

  public static OrderStepUpdated Failed(ServiceBusReceivedMessage message) =>
    StepUpdate(message, ServiceBusPublisher.EventTypes.StepFailed);

  /// <summary>The step result, which workers serialize with the web defaults (camelCase).</summary>
  public static T Result<T>(OrderStepUpdated update)
  {
    Assert.NotNull(update.Result);
    var result = update.Result.Value.Deserialize<T>(ResultJsonOptions);
    Assert.NotNull(result);
    return result;
  }
}
