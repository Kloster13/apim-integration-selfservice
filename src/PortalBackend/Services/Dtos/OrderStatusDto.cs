namespace Services.Dtos;

public record OrderStatusDto(
  Guid Id,
  string IntegrationName,
  string RequestedBy,
  string PartnerName,
  DateTimeOffset CreatedAt,
  string Status,
  List<OrderStepStatus> Steps,
  IReadOnlyList<EnvironmentResultDto> Results,
  IReadOnlyList<QuestionHistoryDto> QuestionHistory);

public record OrderStepStatus(
  Guid Id,
  int StepOrder,
  string ServiceName,
  string DisplayName,
  string? Description,
  string Status,
  string? ErrorUserMessage);

/// <summary>What was set up in one environment. Filled only on a completed order; never holds secrets.</summary>
public record EnvironmentResultDto(string Environment, IReadOnlyList<ResultItemDto> Items);

public record ResultItemDto(string Label, string Value);

public record QuestionHistoryDto(string QuestionText, string AnswerText);
