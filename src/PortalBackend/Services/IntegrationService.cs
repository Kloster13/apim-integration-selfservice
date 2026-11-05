using Entities;
using Entities.Enums;
using Contracts;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Services.Dtos;

namespace Services;

public class IntegrationService(
  IIntegrationTypeRepository integrationRepo,
  IQuestionRepository questionRepository)
{
  public async Task<IntegrationTypeDto?> GetFirstQuestion(Guid integrationId, CancellationToken ct = default)
  {
    var type = await integrationRepo.GetWithStartQuestionAsync(integrationId, ct);
    return type is null ? throw new NotFoundException("Integration not found") : FlowMapping.ToDto(type);
  }

  public async Task<IReadOnlyList<IntegrationType>> GetAllIntegrations(CancellationToken ct = default)
  {
    return await integrationRepo.GetAllAsync(ct);
  }

  public async Task<FlowStateDto> GetNextQuestion(NextQuestionRequest request,
    CancellationToken ct = default)
  {
    var type = await integrationRepo.GetByIdWithQuestionsAsync(request.IntegrationId, ct)
               ?? throw new NotFoundException($"Integration type {request.IntegrationId} not found");

    var path = AnswerValidator.Walk(type, request.Answers);

    return new FlowStateDto(
      path.Next is null ? null : FlowMapping.ToDto(path.Next),
      path.ValidatedAnswers,
      path.Next is null);
  }
  
}
