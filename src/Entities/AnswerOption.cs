namespace Entities;

public class AnswerOption
{
    public Guid Id { get; set; }
    public Guid QuestionId { get; set; }
    public required string Label { get; set; }
    public required string Value { get; set; }

    public Question Question { get; set; } = null!;
    public ICollection<Transition> Transitions { get; set; } = new List<Transition>();
}
