using Messaging.Dtos;

namespace apim_service;

public class OrderProcessingHandler
{
  public async Task HandleAsync(OrderCreatedMessage? message, CancellationToken ct)
  {
    Console.WriteLine($"{message?.OrderId} |{message?.RequestedBy}| {message?.Message}");
  }
}
