namespace Entities;

public class OrderAnswer
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }

    /// <summary>No FK, so order history survives configuration changes.</summary>
    public Guid QuestionId { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string? Environment { get; set; }

    public Order Order { get; set; } = null!;
}
