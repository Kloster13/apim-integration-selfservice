namespace Entities;

public class OrderAnswer
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }

    public Guid QuestionId { get; set; }
    public required string QuestionText { get; set; }
    public required string Value { get; set; }
    public string? Environment { get; set; }

    public Order Order { get; set; } = null!;
}
