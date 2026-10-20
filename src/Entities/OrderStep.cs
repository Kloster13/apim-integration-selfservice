using Entities.Enums;

namespace Entities;

public class OrderStep
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public StepStatus Status { get; set; }

    /// <summary>JSONB payload.</summary>
    public string? Result { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Order Order { get; set; } = null!;
}
