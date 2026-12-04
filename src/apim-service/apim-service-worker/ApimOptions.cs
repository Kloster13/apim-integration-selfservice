using Messaging.Dtos;

namespace apim_service;

public class ApimOptions

{
  public const string SectionName = "Apim";

  /// <summary>Must match MaxDeliveryCount on the apim-service subscription.</summary>
  public int MaxDeliveryCount { get; set; } = 5;

  public Dictionary<ApimEnvironmentName, ApimEnvironment> Environments { get; set; } = new();
}

public class ApimEnvironment
{
  public string AzureSubscriptionId { get; set; } = "";
  public string ServiceName { get; set; } = "";
  public string ResourceGroupName { get; set; } = "";
  public string VaultURI { get; set; } = "";
  /// <summary>
  /// APIM product id per integration name (e.g. "3PL"), since product ids can differ between APIM instances.
  /// Bound from <c>Apim:Environments:{env}:Products:{integration}</c>.
  /// </summary>
  public Dictionary<string, string> Products { get; set; } = new(StringComparer.OrdinalIgnoreCase);

  public bool IsComplete =>
    !string.IsNullOrWhiteSpace(AzureSubscriptionId)
    && !string.IsNullOrWhiteSpace(ServiceName)
    && !string.IsNullOrWhiteSpace(ResourceGroupName)
    && Uri.TryCreate(VaultURI, UriKind.Absolute, out _);
}
