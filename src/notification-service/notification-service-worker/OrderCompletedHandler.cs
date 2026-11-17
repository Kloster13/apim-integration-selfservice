
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;

namespace notification_service_worker;

public class OrderCompletedHandler
{
  public async Task HandleAsync(OrderCompletedMessage message, CancellationToken ct)
  {
    Console.WriteLine($"Order ({message.OrderId} completed" +
                      $"\n Email sent to user: {message.RequestedBy} ");
  }
}
