namespace Entities;

public class IntegrationType
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
