using Messaging.Dtos.ServiceBusMessages;

namespace notification_service_worker;

public class OrderFailedHandler
{
  // Only the code and the user text are used here. The portal has already replaced anything technical.
  public Task HandleAsync(OrderFailedMessage message, CancellationToken ct)
  {
    Console.WriteLine($"Order {message.OrderId} failed" +
                      $"\n Error: {message.ErrorCode} - {message.UserMessage}" +
                      $"\n Email sent to user: {message.RequestedBy} ");
    return Task.CompletedTask;
  }
}
