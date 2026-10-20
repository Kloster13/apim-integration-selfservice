namespace Entities;

public class Transition
{
    public Guid Id { get; set; }
    public Guid FromQuestionId { get; set; }

    /// <summary>Null means the default transition for the question. Must belong to <see cref="FromQuestion"/>.</summary>
    public Guid? WhenOptionId { get; set; }

    /// <summary>Null means the flow ends.</summary>
    public Guid? ToQuestionId { get; set; }

    public Question FromQuestion { get; set; } = null!;
    public AnswerOption? WhenOption { get; set; }
    public Question? ToQuestion { get; set; }
}
