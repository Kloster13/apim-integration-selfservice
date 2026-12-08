using Entities;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Services.Dtos;

namespace Services;

public record PartnerConfig(string PartnerId, List<KeyValuePair<string, string>> Tags);

/// <summary>A question flow that has been walked to the end: the integration type and the validated answers.</summary>
public record CompletedFlow(IntegrationType Type, List<OrderAnswer> Answers);

/// <summary>
/// Everything about the question flow: which question comes next, validating the answers,
/// and reading what the answers say (partner name, partner config).
/// </summary>
public class FlowService(
  IIntegrationTypeRepository integrationRepo,
  IOrderRepository orderRepo)
{
  private const int MaxPartnerNameLength = 200;

  public async Task<IntegrationTypeDto?> GetFirstQuestionAsync(Guid integrationId, CancellationToken ct = default)
  {
    var type = await integrationRepo.GetWithStartQuestionAsync(integrationId, ct);
    return type is null ? throw new NotFoundException("Integration not found") : FlowMapping.ToDto(type);
  }

  public async Task<FlowStateDto> GetNextQuestionAsync(NextQuestionRequest request, CancellationToken ct = default)
  {
    var type = await integrationRepo.GetByIdWithQuestionsAsync(request.IntegrationId, ct)
               ?? throw new NotFoundException($"Integration type {request.IntegrationId} not found");

    var path = AnswerValidator.Walk(type, request.Answers);

    return new FlowStateDto(
      path.Next is null ? null : FlowMapping.ToDto(path.Next),
      path.ValidatedAnswers,
      path.Next is null);
  }

  /// <summary>Validates the answers and requires the flow to be complete (no unanswered question left).</summary>
  public async Task<CompletedFlow> ValidateCompletedFlowAsync(Guid integrationId,
    IReadOnlyList<QuestionAnswerDto> answers, CancellationToken ct = default)
  {
    var type = await integrationRepo.GetByIdWithQuestionsAsync(integrationId, ct)
               ?? throw new NotFoundException($"Integration type {integrationId} not found");

    var path = AnswerValidator.Walk(type, answers);
    if (path.Next is not null)
      throw new FlowValidationException("Flow is not complete.", path.Next.Id);

    return new CompletedFlow(type, path.Answers);
  }

  /// <summary>The partner name from a completed 3PL flow (non-empty and trimmed by the validator).</summary>
  public string GetPartnerName(IReadOnlyList<OrderAnswer> answers)
  {
    var partnerName = answers.Single(a => a.QuestionId == QuestionIds.ThreePlPartnerName).Value;
    if (partnerName.Length > MaxPartnerNameLength)
      throw new FlowValidationException($"Partner name can be at most {MaxPartnerNameLength} characters.",
        QuestionIds.ThreePlPartnerName);
    return partnerName;
  }

  /// <summary>What the Key Vault step needs from the order's answers: the PartnerID and the tags.</summary>
  public async Task<PartnerConfig> GetPartnerConfigAsync(Guid orderId, CancellationToken ct = default)
  {
    var order = await orderRepo.GetWithAnswersAsync(orderId, ct)
                ?? throw new NotFoundException($"Order {orderId} not found");
    return new PartnerConfig(PartnerTagMapper.PartnerId(order.Answers), PartnerTagMapper.Build(order.Answers));
  }
}
