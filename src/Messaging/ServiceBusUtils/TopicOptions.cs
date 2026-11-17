namespace Messaging.ServiceBusUtils;

/// <summary>One Service Bus topic. Subscriptions maps a logical key (used in code) to the subscription name in servicebus-config.json.</summary>
public class TopicOptions
{
  public string Name { get; set; } = "";
  public Dictionary<string, string> Subscriptions { get; set; } = new();
}
