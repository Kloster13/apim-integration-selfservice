namespace Messaging;

using Azure.Messaging.ServiceBus;
using Contracts;
using ServiceBusUtils;
using Microsoft.Extensions.Options;

public class ServiceBusPublisher : IOrderMessagePublisher
{
  public static class MessageProperties
  {
    public const string EventType = "EventType";
    public const string OrderId = "OrderId";
    public const string StepType = "StepType";
  }

  public static class EventTypes
  {
    public const string OrderCompleted = "OrderCompleted";
    public const string OrderFailed = "OrderFailed";
    public const string StepCompleted = "StepCompleted";
    public const string StepFailed = "StepFailed";
    public const string CreateSubscription = "CreateSubscription";
    public const string RegisterPartnerTags = "RegisterPartnerTags";
    public const string CreateEntraIdAccess = "CreateEntraIdAccess";
    
  }

  private readonly ServiceBusSender sender;

  public ServiceBusPublisher(ServiceBusClient client, IOptions<ServiceBusOptions> options)
  {
    sender = client.CreateSender(options.Value.Topics["sbt-selfservice"].Name);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task PublishAsync<T>(
    string eventType,
    T payload,
    string? messageId = null,
    IDictionary<string, object>? extraProperties = null,
    CancellationToken ct = default)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

    var message = new ServiceBusMessage(BinaryData.FromObjectAsJson(payload))
    {
      ContentType = "application/json",
      MessageId = messageId ?? Guid.NewGuid().ToString(),
      ApplicationProperties =
      {
        [MessageProperties.EventType] = eventType
      }
    };

    if (extraProperties is not null)
    {
      foreach (var (key, value) in extraProperties)
      {
        if (value is not null)
          message.ApplicationProperties[key] = value;
      }
    }

    await sender.SendMessageAsync(message, ct);
  }
}
