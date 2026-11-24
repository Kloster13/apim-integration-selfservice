namespace Entities;

/// <summary>Fixed ids of seeded questions that code depends on, so code never has to match on text or order.</summary>
public static class QuestionIds
{
  /// <summary>3PL Q1: What is the name of your company? The answer is stored as <see cref="Order.PartnerName"/>.</summary>
  public static readonly Guid ThreePlPartnerName = Guid.Parse("55555555-0000-0000-0000-000000000001");
}
