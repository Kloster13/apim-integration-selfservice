using Azure;
using Azure.Core;
using Azure.Security.KeyVault.Secrets;

namespace key_vault_service_worker.Clients;

public class KeyVaultClient(TokenCredential credential, ILogger<KeyVaultClient> logger) : IKeyVaultClient
{
  public async Task<IReadOnlyDictionary<string, string>> SetSecretTags(string vaultUri, string keyName,
    List<KeyValuePair<string, string>> tagsToSet)
  {
    var client = new SecretClient(new Uri(vaultUri), credential);
    try
    {
      var result = await client.GetSecretAsync(keyName);
      var previousTags = new Dictionary<string, string>(result.Value.Properties.Tags);

      foreach (var tagPair in tagsToSet)
      {
        result.Value.Properties.Tags[tagPair.Key] = tagPair.Value;
      }

      await client.UpdateSecretPropertiesAsync(result.Value.Properties);
      return previousTags;
    }
    catch (RequestFailedException ex) when (ex.Status == 404)
    {
      logger.LogError(ex.Message);
      throw new RequestFailedException($"{keyName} key not found in Key Vault");
    }
  }

  public async Task RestoreSecretTags(string vaultUri, string keyName, IReadOnlyDictionary<string, string> tags)
  {
    var client = new SecretClient(new Uri(vaultUri), credential);
    var result = await client.GetSecretAsync(keyName);

    result.Value.Properties.Tags.Clear();
    foreach (var (key, value) in tags)
    {
      result.Value.Properties.Tags[key] = value;
    }

    await client.UpdateSecretPropertiesAsync(result.Value.Properties);
  }
}
