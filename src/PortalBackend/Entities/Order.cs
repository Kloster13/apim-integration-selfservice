using Entities.Enums;

namespace Entities;

public class Order
{
    public Guid Id { get; set; }
    public Guid IntegrationTypeId { get; set; }
    public required string RequestedBy { get; set; }
    /// <summary>The partner (company) the order is for. Copied from the answer to the partner-name question.</summary>
    public required string PartnerName { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public OrderStatus Status { get; set; }

    public IntegrationType IntegrationType { get; set; } = null!;
    public ICollection<OrderAnswer> Answers { get; set; } = new List<OrderAnswer>();
    public ICollection<OrderStep> Steps { get; set; } = new List<OrderStep>();
}
