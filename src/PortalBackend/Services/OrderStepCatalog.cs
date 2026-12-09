namespace Services;

public record OrderStepInfo(string DisplayName, string? Description);

/// <summary>
/// The execution steps of an order: the service name a step is stored and routed by, and how it is shown to the
/// partner. The texts are written for the partner and say nothing about Arla's internals.
/// </summary>
public static class OrderStepCatalog
{
  public const string Apim = "apim-service";
  public const string EntraId = "entra-id-service";
  public const string KeyVault = "key-vault-service";

  private static readonly Dictionary<string, OrderStepInfo> Steps = new()
  {
    [Apim] = new("API access",
      "Creates your subscription in Arla's API Management so you can call Arla's APIs."),
    [EntraId] = new("Sign-in credentials",
      "Creates a security group and a client secret so you can authenticate against Arla's APIs."),
    [KeyVault] = new("Partner configuration",
      "Stores your endpoints and settings so Arla can route and send messages to you.")
  };

  /// <summary>How the step is shown. An unknown step falls back to its service name without a description.</summary>
  public static OrderStepInfo Describe(string serviceName) =>
    Steps.GetValueOrDefault(serviceName) ?? new OrderStepInfo(serviceName, null);
}
