using Messaging.Dtos.ServiceBusMessages;

namespace notification_service_worker;

public class OrderFailedHandler
{
  /// <summary>Writes the failed order, its error and the user it is sent to on the console.</summary>
  public Task HandleAsync(OrderFailedMessage message, CancellationToken ct)
  {
    Console.WriteLine($"Order {message.OrderId} failed" +
                      $"\n Error: {message.ErrorCode} - {message.UserMessage}" +
                      $"\n Email sent to user: {message.RequestedBy} ");
    return Task.CompletedTask;
  }
}
