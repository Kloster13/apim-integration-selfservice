using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using PortalWebApi.BackgroundServices.NextStepStrategy;
using Services;

namespace PortalWebApi.BackgroundServices;

public class OrderUpdatedHandler(
  IOrderMessagePublisher publisher,
  OrderService orderService,
  FlowService flowService,
  ILogger<OrderUpdatedHandler> logger)
{
  /// <summary>Applies a step update to the order, then publishes the next command or the order's end event.</summary>
  /// <summary>Applies a step update to the order, then publishes the next command or the order's end event.</summary>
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
        logger.LogInformation("Order {OrderId}: next step {Next} is in progress", message.OrderId,
          result.NextServiceName);
        await DispatchNextStepAsync(message, result.NextServiceName, ct);
        break;
      case StepUpdateOutcome.OrderFailed:
        var errorCode = result.ErrorCode ?? StepErrorCodes.Unexpected;
        var userMessage = result.UserMessage ?? StepErrorMessages.Unexpected;
        logger.LogWarning("Order {OrderId} failed at step {Step}: {ErrorCode}",
          message.OrderId, message.ServiceName, errorCode);
        await publisher.PublishAsync(ServiceBusPublisher.EventTypes.OrderFailed,
          new OrderFailedMessage(message.OrderId, message.RequestedBy, message.ServiceName, errorCode, userMessage),
          $"{message.OrderId}-{ServiceBusPublisher.EventTypes.OrderFailed}", ct: ct);
        break;
      case StepUpdateOutcome.OrderCompleted:
        await publisher.PublishAsync(ServiceBusPublisher.EventTypes.OrderCompleted,
          new OrderCompletedMessage(message.OrderId, message.RequestedBy, result.IntegrationName),
          $"{message.OrderId}-{ServiceBusPublisher.EventTypes.OrderCompleted}", ct: ct);
        break;
    }
  }

  private async Task DispatchNextStepAsync(OrderStepUpdated completed, string? nextService, CancellationToken ct)
  {
    if (nextService is null)
    {
      logger.LogWarning("Order {OrderId}: no next service after {Previous}",
        completed.OrderId, completed.ServiceName);
      return;
    }
    
    IStepDispatcher? dispatcher = nextService switch
    {
      OrderStepCatalog.EntraId => new CreateEntraIdAccessStrategy(orderService),
      OrderStepCatalog.KeyVault => new RegisterPartnerTagsStrategy(orderService, flowService),
      _ => null
    };

    if (dispatcher is null)
    {
      logger.LogWarning("Order {OrderId}: no dispatch implemented for {Previous} -> {Next}",
        completed.OrderId, completed.ServiceName, nextService);
      return;
    }

    await dispatcher.DispatchNextStepAsync(publisher, completed, nextService, ct);
  }
}
