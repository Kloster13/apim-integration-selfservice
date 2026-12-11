using Contracts.Exceptions;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Services;

namespace PortalWebApi.BackgroundServices.NextStepStrategy;

public class CreateEntraIdAccessStrategy(OrderService orderService) : IStepDispatcher
{
  /// <summary>Publishes the CreateEntraIdAccess command for the order.</summary>
  /// <summary>Publishes the CreateEntraIdAccess command for the order.</summary>
  public async Task DispatchNextStepAsync(IOrderMessagePublisher publisher, OrderStepUpdated completed,
    string nextService,
    CancellationToken ct)
  {
    var order = await orderService.GetOrderInfoAsync(completed.OrderId, ct)
                ?? throw new NotFoundException($"Order {completed.OrderId} not found");

    var message = new CreateEntraIdAccess(completed.OrderId,
      order.IntegrationType.Name,
      completed.RequestedBy);
    await publisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateEntraIdAccess, message,
      $"{completed.OrderId}-{ServiceBusPublisher.EventTypes.CreateEntraIdAccess}", ct: ct);
  }
}
