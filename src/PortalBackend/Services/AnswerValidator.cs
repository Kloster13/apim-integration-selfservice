using Entities;
using Entities.Enums;
using Services.Dtos;

namespace Services;

public sealed class FlowValidationException(string message, Guid? questionId = null) : Exception(message)
{
  public Guid? QuestionId { get; } = questionId;
}

internal sealed record PathResult(List<OrderAnswer> Answers, Question? Next, List<QuestionAnswerDto> ValidatedAnswers);

internal static class AnswerValidator
{
  /// <summary>
  /// Follows the answers from the start question along the transitions and validates each one. Returns the answers on
  /// the path and the first unanswered question, or null when the flow has ended.
  /// </summary>
  /// <summary>
  /// Follows the answers from the start question along the transitions and validates each one. Returns the answers on
  /// the path and the first unanswered question, or null when the flow has ended.
  /// </summary>
  public static PathResult Walk(IntegrationType type, IReadOnlyList<QuestionAnswerDto> answers)
  {
    var questions = type.Questions.ToDictionary(q => q.Id);
    var start = type.Questions.SingleOrDefault(q => q.IsStart)
      ?? throw new FlowValidationException("Integration type has no start question.");

    var answersByQuestion = answers
      .GroupBy(a => a.QuestionId)
      .ToDictionary(g => g.Key, g => g.ToList());

    var unknown = answersByQuestion.Keys.FirstOrDefault(id => !questions.ContainsKey(id));
    if (unknown != Guid.Empty)
      throw new FlowValidationException("Answer refers to a question outside this integration.", unknown);

    var result = new List<OrderAnswer>();
    var validated = new List<QuestionAnswerDto>();
    var visited = new HashSet<Guid>();
    var current = start;

    while (current is not null)
    {
      if (!visited.Add(current.Id))
        throw new FlowValidationException("Flow contains a cycle.", current.Id);

      var given = answersByQuestion.GetValueOrDefault(current.Id) ?? [];

      // First unanswered question is where the path stops: it is the next question to send to the client.
      if (given.Count == 0)
        return CheckOrphans(new PathResult(result, current, validated), answersByQuestion, visited);

      result.Add(BuildAnswer(current, given));
      validated.AddRange(given);
      current = NextQuestion(current, given, questions);
    }

    return CheckOrphans(new PathResult(result, null, validated), answersByQuestion, visited);
  }

  private static PathResult CheckOrphans(
    PathResult path, Dictionary<Guid, List<QuestionAnswerDto>> answersByQuestion, HashSet<Guid> visited)
  {
    var orphan = answersByQuestion.Keys.FirstOrDefault(id => !visited.Contains(id));
    if (orphan != Guid.Empty)
      throw new FlowValidationException("Answer belongs to a question that is not on the path.", orphan);

    return path;
  }

  private static OrderAnswer BuildAnswer(Question question, List<QuestionAnswerDto> given)
  {
    string value;

    switch (question.QuestionType)
    {
      case QuestionType.TextInput:
        if (given.Count != 1 || given[0].AnswerId is not null || string.IsNullOrWhiteSpace(given[0].AnswerValue))
          throw new FlowValidationException("Text question needs exactly one non-empty text value.", question.Id);
        value = given[0].AnswerValue!.Trim();
        if (question.TextFormat == TextFormat.Url && !IsHttpsUrl(value))
          throw new FlowValidationException("Must be a valid URL starting with https://", question.Id);
        break;

      case QuestionType.SingleChoice:
        if (given.Count != 1)
          throw new FlowValidationException("Single choice question needs exactly one answer.", question.Id);
        value = FindOption(question, given[0]).Value;
        break;

      case QuestionType.MultipleChoice:
        var options = given.Select(a => FindOption(question, a)).ToList();
        if (options.Select(o => o.Id).Distinct().Count() != options.Count)
          throw new FlowValidationException("Same option selected more than once.", question.Id);
        value = string.Join(", ", options.Select(o => o.Value));
        break;

      default:
        throw new FlowValidationException("Unsupported question type.", question.Id);
    }
    return new OrderAnswer { QuestionId = question.Id, QuestionText = question.Text, Value = value };
  }

  private static bool IsHttpsUrl(string value) =>
    Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

  private static AnswerOption FindOption(Question question, QuestionAnswerDto answer)
  {
    if (answer.AnswerId is null)
      throw new FlowValidationException("Choice question needs an option id.", question.Id);

    return question.AnswerOptions.SingleOrDefault(o => o.Id == answer.AnswerId)
      ?? throw new FlowValidationException("Option does not belong to this question.", question.Id);
  }

  private static Question? NextQuestion(
    Question current, List<QuestionAnswerDto> given, Dictionary<Guid, Question> questions)
  {
    // Only single choice branches on the selected option; everything else uses the default transition.
    var selected = current.QuestionType == QuestionType.SingleChoice ? given.FirstOrDefault()?.AnswerId : null;

    var transition =
      current.OutgoingTransitions.FirstOrDefault(t => selected is not null && t.WhenOptionId == selected)
      ?? current.OutgoingTransitions.FirstOrDefault(t => t.WhenOptionId is null);

    return transition?.ToQuestionId is { } next ? questions[next] : null;
  }
}
