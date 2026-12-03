using System.Text.Json;
using Entities.Enums;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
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
        logger.LogInformation("Order {OrderId}: next step {Next} is in progress", message.OrderId,
          result.NextServiceName);
        await DispatchNextStepAsync(message, result.NextServiceName, ct);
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

  private async Task DispatchNextStepAsync(OrderStepUpdated completed, string? nextService, CancellationToken ct)
  {
    if (nextService != "key-vault-service" || completed.ServiceName != "apim-service" || completed.Result is null)
    {
      logger.LogWarning("Order {OrderId}: no dispatch implemented for {Previous} -> {Next}",
        completed.OrderId, completed.ServiceName, nextService);
      return;
    }

    var apim = completed.Result.Value.Deserialize<ApimStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    if (apim is null || apim.Results.Count == 0) return;

    var message = new RegisterPartnerTagsMessage(
      completed.OrderId,
      completed.RequestedBy,
      apim.Results.Select(r => r.Environment).ToList(),
      apim.Results[0].ApimSubscriptionName);

    await publisher.PublishAsync(ServiceBusPublisher.EventTypes.RegisterPartnerTags, message, ct: ct);
  }
}
