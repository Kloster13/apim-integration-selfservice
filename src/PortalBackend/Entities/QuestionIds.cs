namespace Entities;

/// <summary>Fixed ids of seeded questions that code depends on, so code never has to match on text or order.</summary>
public static class QuestionIds
{
  /// <summary>3PL Q1: What is the name of your company? The answer is stored as <see cref="Order.PartnerName"/>.</summary>
  public static readonly Guid ThreePlPartnerName = Guid.Parse("55555555-0000-0000-0000-000000000001");

  /// <summary>3PL PartnerID: the SAP plant number, for example W381_3PL. Asked right after the partner name.</summary>
  public static readonly Guid ThreePlPartnerId = Guid.Parse("55555555-0000-0000-0000-000000000016");

  /// <summary>3PL Q3: which environments to set up (multiple choice). The answer values are mapped in FlowService.</summary>
  public static readonly Guid ThreePlEnvironments = Guid.Parse("55555555-0000-0000-0000-000000000003");

  // The answers below become tags on the partner's secret in Key Vault.
  /// <summary>3PL Q5: endpoint for Warehouse Outbound Instructions.</summary>
  public static readonly Guid ThreePlWarehouseOutboundUrl = Guid.Parse("55555555-0000-0000-0000-000000000005");
  /// <summary>3PL Q6: endpoint for Despatch Advice.</summary>
  public static readonly Guid ThreePlDespatchAdviceUrl = Guid.Parse("55555555-0000-0000-0000-000000000006");
  /// <summary>3PL Q8: endpoint for Item Data Notifications (only asked when Q7 is yes).</summary>
  public static readonly Guid ThreePlItemDataUrl = Guid.Parse("55555555-0000-0000-0000-000000000008");
  /// <summary>3PL Q10: endpoint for Order Messages (only asked when Q9 is yes).</summary>
  public static readonly Guid ThreePlOrderMessageUrl = Guid.Parse("55555555-0000-0000-0000-000000000010");
  /// <summary>3PL Q11: how Arla authenticates. The answer values are oauth2, basic and api_key.</summary>
  public static readonly Guid ThreePlAuthentication = Guid.Parse("55555555-0000-0000-0000-000000000011");
  /// <summary>3PL Q12: which OAuth flow. The answer values are client_credentials and ropc.</summary>
  public static readonly Guid ThreePlOAuthFlow = Guid.Parse("55555555-0000-0000-0000-000000000012");
  /// <summary>3PL Q13: the partner's token URL.</summary>
  public static readonly Guid ThreePlTokenUrl = Guid.Parse("55555555-0000-0000-0000-000000000013");
  /// <summary>3PL Q14: the partner's OAuth client id.</summary>
  public static readonly Guid ThreePlClientId = Guid.Parse("55555555-0000-0000-0000-000000000014");
  /// <summary>3PL Q15: name of the API key header.</summary>
  public static readonly Guid ThreePlApiKeyHeader = Guid.Parse("55555555-0000-0000-0000-000000000015");
}
