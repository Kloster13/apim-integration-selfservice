using System.Collections.Concurrent;

namespace Messaging;

using Azure.Messaging.ServiceBus;
using Contracts;
using Dtos;
using ServiceBusUtils;
using Microsoft.Extensions.Options;

public class ServiceBusPublisher(ServiceBusClient client, IOptions<ServiceBusOptions> options):IOrderMessagePublisher
{
  private readonly ConcurrentDictionary<string, ServiceBusSender> senders = new();
  
  public async Task PublishAsync<T>(string topicKey, T message, CancellationToken ct)
  {
    var sender = senders.GetOrAdd(topicKey, key => client.CreateSender(options.Value.Topics[topicKey].Name));
    var sbMessage = new ServiceBusMessage(BinaryData.FromObjectAsJson(message))
    {
      ContentType = "application/json",
      Subject = typeof(T).Name 
    };

    await sender.SendMessageAsync(sbMessage, ct);
  }
}
