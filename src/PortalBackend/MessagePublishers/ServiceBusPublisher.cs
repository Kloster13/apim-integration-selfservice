using Azure.Messaging.ServiceBus;
using Contracts.ServiceBusContracts;
using Messaging;
using Microsoft.Extensions.Configuration;

namespace MessagePublishers;

public class ServiceBusPublisher(ServiceBusClient client, IConfiguration config):IOrderMessagesPublisher
{
  private readonly ServiceBusSender sender = client.CreateSender(config["ServiceBus:TopicName"]); 
  public async Task PublishOrderCreatedAsync(OrderCreatedMessage message, CancellationToken ct)
  {
    var sbMessage = new ServiceBusMessage(BinaryData.FromObjectAsJson(message))
    {
      MessageId = message.OrderId.ToString(), 
      ContentType = "application/json",
      Subject = nameof(OrderCreatedMessage)  
    };

    await sender.SendMessageAsync(sbMessage, ct);
  }
}
