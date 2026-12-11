using Entities;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Messaging.Dtos;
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

  /// <summary>The integration type with its start question. Throws <see cref="NotFoundException"/> if it does not exist.</summary>
  /// <summary>The integration type with its start question. Throws <see cref="NotFoundException"/> if it does not exist.</summary>
  public async Task<IntegrationTypeDto?> GetFirstQuestionAsync(Guid integrationId, CancellationToken ct = default)
  {
    var type = await integrationRepo.GetWithStartQuestionAsync(integrationId, ct);
    return type is null ? throw new NotFoundException("Integration not found") : FlowMapping.ToDto(type);
  }

  /// <summary>Validates the answers given so far and returns the next question, or a complete flow.</summary>
  /// <summary>Validates the answers given so far and returns the next question, or a complete flow.</summary>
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

  // Option values of the environments question.
  private static readonly Dictionary<string, ApimEnvironmentName> EnvironmentsByOptionValue =
    new(StringComparer.OrdinalIgnoreCase)
    {
      ["sandbox"] = ApimEnvironmentName.SB,
      ["dev"] = ApimEnvironmentName.DEV,
      ["qa"] = ApimEnvironmentName.QA,
      ["prod"] = ApimEnvironmentName.PROD
    };

  /// <summary>The environments the partner chose in a completed 3PL flow.</summary>
  /// <param name="answers">The answers the flow was validated from.</param>
  public IReadOnlyList<ApimEnvironmentName> GetEnvironments(CompletedFlow flow, IReadOnlyList<QuestionAnswerDto> answers)
  {
    var questionId = QuestionIds.ThreePlEnvironments;
    var question = flow.Type.Questions.SingleOrDefault(q => q.Id == questionId)
                   ?? throw new InvalidOperationException($"Integration type {flow.Type.Name} has no environments question.");

    var environments = answers
      .Where(a => a.QuestionId == questionId && a.AnswerId is not null)
      .Select(a => question.AnswerOptions.Single(o => o.Id == a.AnswerId).Value)
      .Select(ToEnvironment)
      .Distinct()
      .ToList();

    if (environments.Count == 0)
      throw new FlowValidationException("Choose at least one environment.", questionId);

    return environments;
  }

  /// <summary>
  /// The environments of a saved order, read from its stored answer. A multiple choice answer is stored as the option
  /// values joined with ", ", e.g. "sandbox, qa".
  /// </summary>
  public IReadOnlyList<ApimEnvironmentName> GetEnvironments(IEnumerable<OrderAnswer> answers)
  {
    var stored = answers.SingleOrDefault(a => a.QuestionId == QuestionIds.ThreePlEnvironments)?.Value
                 ?? throw new InvalidOperationException("The order has no environments answer.");

    var environments = stored
      .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
      .Select(ToEnvironment)
      .Distinct()
      .ToList();

    if (environments.Count == 0)
      throw new InvalidOperationException("The order's environments answer is empty.");

    return environments;
  }

  private static ApimEnvironmentName ToEnvironment(string optionValue) =>
    EnvironmentsByOptionValue.TryGetValue(optionValue, out var env)
      ? env
      : throw new FlowValidationException($"Unknown environment '{optionValue}'.", QuestionIds.ThreePlEnvironments);

  /// <summary>What the Key Vault step needs from the order's answers: the PartnerID and the tags.</summary>
  public async Task<PartnerConfig> GetPartnerConfigAsync(Guid orderId, CancellationToken ct = default)
  {
    var order = await orderRepo.GetWithAnswersAsync(orderId, ct)
                ?? throw new NotFoundException($"Order {orderId} not found");
    return new PartnerConfig(PartnerTagMapper.PartnerId(order.Answers), PartnerTagMapper.Build(order.Answers));
  }
}
