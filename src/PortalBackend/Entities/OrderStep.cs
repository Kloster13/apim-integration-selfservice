using Entities.Enums;

namespace Entities;

public class OrderStep
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public required string ServiceName { get; set; }

    /// <summary>Position in the execution order.</summary>
    public int StepOrder { get; set; }
    public StepStatus Status { get; set; }

    /// <summary>JSONB payload.</summary>
    public string? Result { get; set; }

    /// <summary>A fixed code from the worker, e.g. ALREADY_EXISTS. Set only on a failed step.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>Text written in advance by the worker, safe to show to the partner. Set only on a failed step.</summary>
    public string? UserMessage { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Order Order { get; set; } = null!;
}
