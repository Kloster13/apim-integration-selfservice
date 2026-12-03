using Azure.Core;
using Azure.Security.KeyVault.Secrets;

namespace apim_service.Clients;

public class KeyVaultClient(TokenCredential credential, ILogger<KeyVaultClient> logger) : IKeyVaultClient
{
  public async Task<string> SetSecretAsync(string vaultUri, string secretName, string secretValue)
  {
    var client = new SecretClient(new Uri(vaultUri), credential);
    var result = await client.SetSecretAsync(new KeyVaultSecret(secretName, secretValue));
    logger.LogInformation("Secret: {SecretName} successfully saved", secretName);
    
    
    return result.Value.Name;
  }
}
