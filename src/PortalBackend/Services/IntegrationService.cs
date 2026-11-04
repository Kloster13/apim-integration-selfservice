using Entities;
using Entities.Enums;
using Contracts;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Services.Dtos;

namespace Services;

public class IntegrationService(
  IIntegrationTypeRepository integrationTypeRepository,
  IQuestionRepository questionRepository)
{
  public async Task<IntegrationTypeDto?> GetFirstQuestion(Guid integrationId, CancellationToken ct = default)
  {
    var type = await integrationTypeRepository.GetWithStartQuestionAsync(integrationId, ct);
    return type is null ? throw new NotFoundException("Integration not found") : FlowMapping.ToDto(type);
  }

  public async Task<IReadOnlyList<IntegrationType>> GetAllIntegrations(CancellationToken ct = default)
  {
    return await integrationTypeRepository.GetAllAsync(ct);
  }

  public async Task<QuestionDto?> GetNextQuestion(QuestionsWithAnswersRequest request,
    CancellationToken ct = default)
  {
    // TODO NOT IMPLEMENTED
    // VALIDATE
    var integration = await integrationTypeRepository.GetWithStartQuestionAsync(request.IntegrationId, ct);

    if (integration is null) 
      throw new NotFoundException("Integration not for found");
    foreach (var question in integration.Questions)
    {
      var questionAnswer = request.Answers.SingleOrDefault(a => a.QuestionId == question.Id);
      if (questionAnswer is null)
      {
        var questionToReturn = questionRepository.GetByIdAsync(question.Id, ct).Result;
        return questionToReturn is null ? throw new NotFoundException("No new questions found") : FlowMapping.ToDto(question);
      }
    }
    return null;
  }
  
}
