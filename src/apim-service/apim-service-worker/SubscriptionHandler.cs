using System.Text.Json;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;

namespace apim_service;

public class SubscriptionHandler(IOrderMessagePublisher publisher)
{
  private const string ServiceName = "apim-service";

  public async Task HandleCreateSubscriptionAsync(CreateSubscriptionMessage? message, CancellationToken ct)
  {
    try
    {
      if (message is null)
        throw new BusinessException("Message is null");

      ApimStepResult result = CreateSubscriptionAsync(message);
      await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepCompleted,
        new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: true,
          Result: JsonSerializer.Serialize(result)),
        ct: ct);
    }
    catch (Exception e)
    {
      await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepFailed,
        new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: false,
          ErrorMessage: e.Message), ct: ct);
    }
  }

  private ApimStepResult CreateSubscriptionAsync(CreateSubscriptionMessage message)
  {
    // TODO Implement
    Console.WriteLine($"Requested by: {message.RequestedBy}, OrderId: {message.OrderId}");

    return new ApimStepResult("testsubis", "testsubname", "testapiproduct");
  }

  private class BusinessException(string message) : Exception(message);
}
