using Entities.Enums;

namespace Entities;

public class Question
{
    public Guid Id { get; set; }
    public Guid IntegrationTypeId { get; set; }
    public int QuestionOrder { get; set; }
    public required string Text { get; set; }
    public QuestionType QuestionType { get; set; }
    public bool IsRequired { get; set; }

    /// <summary>Only used for TextInput questions.</summary>
    public TextFormat TextFormat { get; set; } = TextFormat.None;

    /// <summary>Only one question per integration type may be the start question.</summary>
    public bool IsStart { get; set; }

    public IntegrationType IntegrationType { get; set; } = null!;
    public ICollection<AnswerOption> AnswerOptions { get; set; } = new List<AnswerOption>();
    public ICollection<Transition> OutgoingTransitions { get; set; } = new List<Transition>();
    public ICollection<Transition> IncomingTransitions { get; set; } = new List<Transition>();
}
