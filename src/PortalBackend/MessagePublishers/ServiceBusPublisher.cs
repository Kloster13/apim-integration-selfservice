using Azure.Messaging.ServiceBus;
using Contracts.ServiceBusContracts;
using Messaging.Dtos;
using Messaging.ServiceBusUtils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace MessagePublishers;

public class ServiceBusPublisher(ServiceBusClient client, IOptions<ServiceBusOptions> options):IOrderMessagesPublisher
{
  private readonly ServiceBusSender sender = client.CreateSender(options.Value.Topics["OrderCreated"].Name); 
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
