using Contracts.Exceptions;
using Entities.Enums;
using Messaging.Contracts;
using Messaging.Dtos;
using Services;

namespace PortalWebApi.BackgroundServices;

public class OrderUpdatedHandler(IOrderMessagePublisher publisher,OrderService orderService, ILogger<OrderUpdatedHandler> logger)
{
  public async Task HandleAsync(OrderStepUpdated message, CancellationToken ct)
  {
    logger.LogInformation("Order {OrderId} requested by {RequestedBy}",
      message.OrderId, message.RequestedBy);
    var order = await orderService.GetOrderInfo(message.OrderId);
    if (order is null) throw new NotFoundException("Order not found");

    await orderService.UpdateOrderStatusAsync(message.OrderId, OrderStatus.Completed, ct);

    var messageToReturn = new OrderCompletedMessage(message.OrderId, message.RequestedBy, order.IntegrationType.Name);
    await publisher.PublishAsync("OrderCompleted", messageToReturn, ct);
  }
}
