using Messaging.Dtos;

namespace key_vault_service_worker;

public class KeyVaultOptions
{
  public const string SectionName = "KeyVault";

  public Dictionary<ApimEnvironmentName, ApimEnvironment> Environments { get; set; } = new();
}

public class ApimEnvironment
{
  public string VaultURI { get; set; } = "";
}
