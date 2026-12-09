using Entities;

namespace Services.Dtos;

public class FlowMapping
{
  public static IntegrationTypeDto ToDto(IntegrationType type) => new(
    type.Id, type.Name, type.Description,
    type.Questions.OrderBy(q => q.QuestionOrder).Select(ToDto).ToList());

  public static QuestionDto ToDto(Question q) => new(
    q.Id, q.QuestionOrder, q.Text, q.QuestionType, q.TextFormat, q.IsRequired, q.IsStart,
    q.AnswerOptions.Select(o => new AnswerOptionDto(o.Id, o.Label, o.Value)).ToList());
}
