namespace Entities;

public class IntegrationType
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }

    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
