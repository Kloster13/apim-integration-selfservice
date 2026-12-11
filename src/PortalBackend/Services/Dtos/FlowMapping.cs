using Entities;

namespace Services.Dtos;

public class FlowMapping
{
  /// <summary>Maps an integration type and its questions, ordered by question order.</summary>
  /// <summary>Maps an integration type and its questions, ordered by question order.</summary>
  public static IntegrationTypeDto ToDto(IntegrationType type) => new(
    type.Id, type.Name, type.Description,
    type.Questions.OrderBy(q => q.QuestionOrder).Select(ToDto).ToList());

  /// <summary>Maps a question and its answer options.</summary>
  /// <summary>Maps a question and its answer options.</summary>
  public static QuestionDto ToDto(Question q) => new(
    q.Id, q.QuestionOrder, q.Text, q.QuestionType, q.TextFormat, q.IsRequired, q.IsStart,
    q.AnswerOptions.Select(o => new AnswerOptionDto(o.Id, o.Label, o.Value)).ToList());
}
