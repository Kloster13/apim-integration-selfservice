namespace Messaging.ServiceBusUtils;

public class ServiceBusOptions
{
  public string ConnectionString { get; set; } = "";
  public Dictionary<string, TopicOptions> Topics { get; set; } = new();
}
