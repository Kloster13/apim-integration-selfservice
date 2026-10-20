namespace Entities;

public class AnswerOption
{
    public Guid Id { get; set; }
    public Guid QuestionId { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;

    public Question Question { get; set; } = null!;
    public ICollection<Transition> Transitions { get; set; } = new List<Transition>();
}
