using Entities.Enums;

namespace Services.Dtos;

// From server
public record IntegrationSummaryDto(Guid Id, string Name, string Description);

public record IntegrationTypeDto(
  Guid Id, string Name, string Description, IReadOnlyList<QuestionDto> Questions);

public record QuestionDto(
  Guid Id, int Order, string Text, QuestionType QuestionType, TextFormat TextFormat, bool IsRequired, bool IsStart,
  IReadOnlyList<AnswerOptionDto> Options);

public record AnswerOptionDto(Guid Id, string Label, string Value);

public record TransitionDto(Guid? WhenOptionId, Guid? ToQuestionId);

public record FlowStateDto(
  QuestionDto? NextQuestion,
  IReadOnlyList<QuestionAnswerDto> Answers,
  bool IsComplete);

// From Client
public record NextQuestionRequest(Guid IntegrationId,string RequestedBy, IReadOnlyList<QuestionAnswerDto> Answers);

public record CreateOrderRequest(Guid IntegrationId,string RequestedBy, IReadOnlyList<QuestionAnswerDto> Answers);

public record QuestionAnswerDto(Guid QuestionId, Guid? AnswerId, string? AnswerValue);
