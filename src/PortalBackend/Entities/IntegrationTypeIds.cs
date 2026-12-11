namespace Entities;

/// <summary>Fixed ids of the seeded integration types.</summary>
public static class IntegrationTypeIds
{
  /// <summary>Integration type "3PL".</summary>
  public static readonly Guid ThreePl = Guid.Parse("11111111-0000-0000-0000-000000000002");

  /// <summary>
  /// The types an order can be placed for. Only these are offered on the start page.
  /// </summary>
  public static readonly IReadOnlySet<Guid> Orderable = new HashSet<Guid> { ThreePl };
}
