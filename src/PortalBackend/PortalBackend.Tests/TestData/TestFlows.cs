using Entities;
using Entities.Enums;
using Services.Dtos;

namespace PortalBackend.Tests.TestData;

/// <summary>
/// A small 3PL question flow in memory. It uses the real ids for partner name, PartnerID and environments, so the code
/// that looks those answers up works on it:
/// PartnerName -> PartnerId -> Environments (multiple choice) -> Direction (single choice)
///   push -> EndpointUrl (https URL) -> end;  pull (default) -> end
/// </summary>
public static class TestFlows
{
  public static readonly Guid DirectionQuestion = Guid.Parse("99999999-0000-0000-0000-000000000001");
  public static readonly Guid EndpointUrlQuestion = Guid.Parse("99999999-0000-0000-0000-000000000002");

  public static readonly Guid EnvSandbox = Guid.Parse("99999999-0000-0000-0001-000000000001");
  public static readonly Guid EnvDev = Guid.Parse("99999999-0000-0000-0001-000000000002");
  public static readonly Guid EnvQa = Guid.Parse("99999999-0000-0000-0001-000000000003");
  public static readonly Guid EnvProd = Guid.Parse("99999999-0000-0000-0001-000000000004");
  public static readonly Guid EnvUnknown = Guid.Parse("99999999-0000-0000-0001-000000000005");

  public static readonly Guid DirPush = Guid.Parse("99999999-0000-0000-0002-000000000001");
  public static readonly Guid DirPull = Guid.Parse("99999999-0000-0000-0002-000000000002");

  public const string TypeName = "3PL";

  /// <param name="id">The integration type id. Defaults to the 3PL id, which can be ordered.</param>
  /// <param name="withUnknownEnvironment">Adds an environment option whose value the code does not know.</param>
  public static IntegrationType ThreePl(Guid? id = null, bool withUnknownEnvironment = false)
  {
    var type = new IntegrationType { Id = id ?? IntegrationTypeIds.ThreePl, Name = TypeName, Description = "3PL partner" };

    var partnerName = Question(type, QuestionIds.ThreePlPartnerName, 1, "Company name?", QuestionType.TextInput, isStart: true);
    var partnerId = Question(type, QuestionIds.ThreePlPartnerId, 2, "PartnerID?", QuestionType.TextInput);
    var environments = Question(type, QuestionIds.ThreePlEnvironments, 3, "Environments?", QuestionType.MultipleChoice);
    Option(environments, EnvSandbox, "sandbox");
    Option(environments, EnvDev, "dev");
    Option(environments, EnvQa, "qa");
    Option(environments, EnvProd, "prod");
    if (withUnknownEnvironment)
      Option(environments, EnvUnknown, "mars");

    var direction = Question(type, DirectionQuestion, 4, "Push or pull?", QuestionType.SingleChoice);
    Option(direction, DirPush, "push");
    Option(direction, DirPull, "pull");

    var url = Question(type, EndpointUrlQuestion, 5, "Endpoint URL?", QuestionType.TextInput);
    url.TextFormat = TextFormat.Url;

    Transition(partnerName, partnerId);
    Transition(partnerId, environments);
    Transition(environments, direction);
    Transition(direction, url, whenOption: DirPush);
    Transition(direction, null);
    Transition(url, null);

    return type;
  }

  /// <summary>A flow whose two questions point at each other.</summary>
  public static IntegrationType Cycle(out Guid first, out Guid second)
  {
    var type = new IntegrationType { Id = Guid.NewGuid(), Name = "Cycle", Description = "Broken flow" };
    var a = Question(type, Guid.NewGuid(), 1, "A?", QuestionType.TextInput, isStart: true);
    var b = Question(type, Guid.NewGuid(), 2, "B?", QuestionType.TextInput);
    Transition(a, b);
    Transition(b, a);
    first = a.Id;
    second = b.Id;
    return type;
  }

  public static QuestionAnswerDto Text(Guid questionId, string value) => new(questionId, null, value);
  public static QuestionAnswerDto Choice(Guid questionId, Guid optionId) => new(questionId, optionId, null);

  /// <summary>Answers that complete <see cref="ThreePl"/>.</summary>
  public static List<QuestionAnswerDto> CompleteAnswers(
    string partnerName = "Acme Logistics",
    string partnerId = "PL02_3PL",
    Guid[]? environments = null,
    bool push = false)
  {
    var answers = new List<QuestionAnswerDto>
    {
      Text(QuestionIds.ThreePlPartnerName, partnerName),
      Text(QuestionIds.ThreePlPartnerId, partnerId)
    };
    answers.AddRange((environments ?? [EnvSandbox]).Select(e => Choice(QuestionIds.ThreePlEnvironments, e)));
    if (push)
    {
      answers.Add(Choice(DirectionQuestion, DirPush));
      answers.Add(Text(EndpointUrlQuestion, "https://partner.example.com/inbound"));
    }
    else
    {
      answers.Add(Choice(DirectionQuestion, DirPull));
    }

    return answers;
  }

  private static Question Question(IntegrationType type, Guid id, int order, string text, QuestionType questionType,
    bool isStart = false)
  {
    var question = new Question
    {
      Id = id,
      IntegrationTypeId = type.Id,
      IntegrationType = type,
      QuestionOrder = order,
      Text = text,
      QuestionType = questionType,
      IsRequired = true,
      IsStart = isStart
    };
    type.Questions.Add(question);
    return question;
  }

  private static void Option(Question question, Guid id, string value) =>
    question.AnswerOptions.Add(new AnswerOption
    {
      Id = id, QuestionId = question.Id, Question = question, Label = value.ToUpperInvariant(), Value = value
    });

  private static void Transition(Question from, Question? to, Guid? whenOption = null) =>
    from.OutgoingTransitions.Add(new Transition
    {
      Id = Guid.NewGuid(),
      FromQuestionId = from.Id,
      FromQuestion = from,
      WhenOptionId = whenOption,
      ToQuestionId = to?.Id,
      ToQuestion = to
    });
}
