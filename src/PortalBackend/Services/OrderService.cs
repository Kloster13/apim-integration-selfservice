using Entities;
using Entities.Enums;
using Contracts;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Services.Dtos;

namespace Services;

public class OrderService(IOrderRepository orderRepo, IIntegrationTypeRepository integrationRepo, IUnitOfWork uow)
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

    return new OrderConfirmationResponse();
  }
}
