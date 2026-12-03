using Azure.Core;
using Azure.Security.KeyVault.Secrets;

namespace key_vault_service_worker.Clients;

  public class KeyVaultClient(TokenCredential credential, ILogger<KeyVaultClient> logger) : IKeyVaultClient
  {
    public async Task SetSecretTags(string vaultUri, string keyName)
    {
      var client = new SecretClient(new Uri(vaultUri), credential);
      var result = await client.GetSecretAsync(keyName);
      result.Value.Properties.Tags["testtagname"] = "testtagvalue";
      await client.UpdateSecretPropertiesAsync(result.Value.Properties);
    }
  }

