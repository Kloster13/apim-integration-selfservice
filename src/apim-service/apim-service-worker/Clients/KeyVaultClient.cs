using Azure.Core;
using Azure.Security.KeyVault.Secrets;

namespace apim_service.Clients;

public class KeyVaultClient(TokenCredential credential, ILogger<KeyVaultClient> logger) : IKeyVaultClient
{
  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<string> SetSecretAsync(string vaultUri, string secretName, string secretValue,
    IReadOnlyDictionary<string, string> tags)
  {
    var client = new SecretClient(new Uri(vaultUri), credential);
    var secret = new KeyVaultSecret(secretName, secretValue);
    foreach (var (key, value) in tags)
      secret.Properties.Tags[key] = value;

    var result = await client.SetSecretAsync(secret);
    logger.LogInformation("Secret: {SecretName} successfully saved", secretName);

    return result.Value.Name;
  }
}
