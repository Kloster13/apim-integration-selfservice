namespace Entities;

public class OrderAnswer
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }

    /// <summary>No FK, so order history survives configuration changes.</summary>
    public Guid QuestionId { get; set; }
    public required string QuestionText { get; set; }
    public required string Value { get; set; }
    public string? Environment { get; set; }

    public Order Order { get; set; } = null!;
}
