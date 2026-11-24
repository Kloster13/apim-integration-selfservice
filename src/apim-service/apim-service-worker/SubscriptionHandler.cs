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

  // camelCase, so results from different workers look the same
  private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

  public async Task HandleCreateSubscriptionAsync(CreateSubscriptionMessage message, CancellationToken ct)
  {
    ApimStepResult result;
    try
    {
      result = CreateSubscriptionAsync(message);
    }
    catch (BusinessException e)
    {
      // A final failure that a retry cannot fix: report it. Other exceptions (transient) bubble up,
      // so the consumer abandons the message and Service Bus delivers it again.
      await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepFailed,
        new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: false,
          ErrorMessage: e.Message), ct: ct);
      return;
    }

    await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepCompleted,
      new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: true,
        Result: JsonSerializer.SerializeToElement(result, ResultJsonOptions)),
      ct: ct);
  }

  private ApimStepResult CreateSubscriptionAsync(CreateSubscriptionMessage message)
  {
    // TODO Implement
    Console.WriteLine($"Requested by: {message.RequestedBy}, OrderId: {message.OrderId}");

    return new ApimStepResult("testsubis", "testsubname", "testapiproduct");
  }

  private class BusinessException(string message) : Exception(message);
}
