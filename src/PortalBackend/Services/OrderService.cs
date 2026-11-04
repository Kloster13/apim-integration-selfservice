using Entities;
using Entities.Enums;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Messaging.Contracts;
using Messaging.Dtos;
using Services.Dtos;

namespace Services;

public class OrderService(IOrderRepository orderRepo, IIntegrationTypeRepository integrationRepo, IUnitOfWork uow, IOrderMessagePublisher messagePublisher)
{
  public async Task<OrderConfirmationResponse> CreateOrder(QuestionsWithAnswersRequest request, CancellationToken ct = default)
  {
    var type = await integrationRepo.GetByIdWithQuestionsAsync(request.IntegrationId, ct)
      ?? throw new NotFoundException($"Integration type {request.IntegrationId} not found");

    var path = AnswerValidator.Walk(type, request.Answers);
    if (path.Next is not null)
      throw new FlowValidationException("Flow is not complete.", path.Next.Id);

    var toCreate = new Order
    {
      IntegrationTypeId = request.IntegrationId,
      RequestedBy = request.RequestedBy,
      CreatedAt = DateTimeOffset.UtcNow,
      Status = OrderStatus.Received,
      Answers = path.Answers
    };
    
    await orderRepo.CreateOrder(toCreate, ct);
    await uow.SaveChangesAsync(ct);
    
    await messagePublisher.PublishAsync("OrderCreated",new OrderCreatedMessage(toCreate.Id,toCreate.RequestedBy,type.Name),CancellationToken.None);

    return new OrderConfirmationResponse();
  }

  public async Task<Order?> GetOrderInfo(Guid orderId)
  {
    return await orderRepo.GetByIdAsync(orderId);
  }

  public async Task UpdateOrderStatusAsync(Guid orderId, OrderStatus status, CancellationToken ct = default)
  {
    var order = await orderRepo.GetTrackedByIdAsync(orderId, ct)
      ?? throw new NotFoundException($"Order {orderId} not found");

    order.Status = status;
    await uow.SaveChangesAsync(ct);
  }
}
