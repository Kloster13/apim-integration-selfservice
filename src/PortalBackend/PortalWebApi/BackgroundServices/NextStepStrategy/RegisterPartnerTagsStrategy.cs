using Contracts.Exceptions;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Services;

namespace PortalWebApi.BackgroundServices.NextStepStrategy;

public class RegisterPartnerTagsStrategy(OrderService orderService, FlowService flowService) : IStepDispatcher
{
  /// <summary>Publishes the RegisterPartnerTags command built from the APIM result and the order's answers.</summary>
  /// <summary>Publishes the RegisterPartnerTags command built from the APIM result and the order's answers.</summary>
  public async Task DispatchNextStepAsync(IOrderMessagePublisher publisher, OrderStepUpdated completed,
    string nextService, CancellationToken ct)
  {
    var apim = await orderService.GetStepResultAsync<ApimStepResult>(completed.OrderId, OrderStepCatalog.Apim, ct);
    if (apim.Results.Count == 0)
      throw new InvalidOperationException($"Order {completed.OrderId}: the APIM step returned no subscriptions.");

    var order = await orderService.GetOrderInfoAsync(completed.OrderId, ct)
                ?? throw new NotFoundException($"Order {completed.OrderId} not found");
    var partner = await flowService.GetPartnerConfigAsync(completed.OrderId, ct);

    var message = new RegisterPartnerTagsMessage(
      completed.OrderId,
      completed.RequestedBy,
      apim.Results.Select(r => r.Environment).ToList(),
      apim.Results[0].ApimSubscriptionName,
      partner.PartnerId,
      partner.Tags,
      order.CreatedAt);

    await publisher.PublishAsync(ServiceBusPublisher.EventTypes.RegisterPartnerTags, message,
      $"{completed.OrderId}-{ServiceBusPublisher.EventTypes.RegisterPartnerTags}", ct: ct);
  }
}
