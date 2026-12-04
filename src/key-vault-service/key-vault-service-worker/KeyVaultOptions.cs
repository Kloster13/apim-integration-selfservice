using Messaging.Dtos;

namespace key_vault_service_worker;

public class KeyVaultOptions
{
  public const string SectionName = "KeyVault";

  /// <summary>Must match MaxDeliveryCount on the key-vault-service subscription.</summary>
  public int MaxDeliveryCount { get; set; } = 5;

  public Dictionary<ApimEnvironmentName, ApimEnvironment> Environments { get; set; } = new();
}

public class ApimEnvironment
{
  public string VaultURI { get; set; } = "";

  /// <summary>The SAP system of the environment (for example DSA, QSA or PS1). Set as the SystemID tag.</summary>
  public string SystemID { get; set; } = "";
}
