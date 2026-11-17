using Messaging.Contracts;
using Messaging.Dtos;

namespace apim_service;

public class OrderProcessingHandler(IOrderMessagePublisher publisher)
{
  public async Task HandleAsync(OrderCreatedMessage message, CancellationToken ct)
  {
    Console.WriteLine($"{message.RequestedBy}| {message.Message}");
    var messageToReturn = new OrderStepUpdated(message.OrderId, message.RequestedBy, "apim-service", Succeeded: true);
    await publisher.PublishAsync("OrderStepUpdated", messageToReturn, ct);
  }
}
