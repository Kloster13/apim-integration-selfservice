using Entities.Enums;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Services;

namespace PortalWebApi.BackgroundServices;

public class OrderUpdatedHandler(
  IOrderMessagePublisher publisher,
  OrderService orderService,
  ILogger<OrderUpdatedHandler> logger)
{
  public async Task HandleAsync(OrderStepUpdated message, CancellationToken ct)
  {
    logger.LogInformation("Order {OrderId} requested by {RequestedBy}: step {Step} succeeded={Succeeded}",
      message.OrderId, message.RequestedBy, message.ServiceName, message.Succeeded);

    var result = await orderService.ApplyStepUpdateAsync(message, ct);

    switch (result.Outcome)
    {
      case StepUpdateOutcome.Ignored:
        logger.LogWarning("Ignored update for order {OrderId} step {Step}: not valid in its current state",
          message.OrderId, message.ServiceName);
        break;
      case StepUpdateOutcome.Advanced:
        // TODO: send the command to the next step's service once it has a topic.
        logger.LogInformation("Order {OrderId}: next step {Next} is in progress", message.OrderId,
          result.NextServiceName);
        break;
      case StepUpdateOutcome.OrderFailed:
        logger.LogWarning("Order {OrderId} failed at step {Step}: {Error}",
          message.OrderId, message.ServiceName, message.ErrorMessage);
        break;
      case StepUpdateOutcome.OrderCompleted:
        await publisher.PublishAsync(ServiceBusPublisher.EventTypes.OrderCompleted,
          new OrderCompletedMessage(message.OrderId, message.RequestedBy, result.IntegrationName), ct: ct);
        break;
    }
  }
}
