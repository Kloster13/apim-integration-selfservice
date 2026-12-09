using Azure;
using Azure.Core;
using Azure.Security.KeyVault.Secrets;

namespace key_vault_service_worker.Clients;

public class KeyVaultClient(TokenCredential credential) : IKeyVaultClient
{
  public async Task<DateTimeOffset?> GetCreatedOnAsync(string vaultUri, string secretName)
  {
    var client = new SecretClient(new Uri(vaultUri), credential);

    try
    {
      // Each update of the value adds a version, so the oldest version tells when the secret was first created.
      DateTimeOffset? earliest = null;
      await foreach (var version in client.GetPropertiesOfSecretVersionsAsync(secretName))
      {
        if (version.CreatedOn is { } created && (earliest is null || created < earliest))
          earliest = created;
      }

      if (earliest is not null)
        return earliest;
    }
    catch (RequestFailedException ex) when (ex.Status == 404)
    {
      // No active secret. Look for a soft-deleted one below.
    }

    try
    {
      DeletedSecret deleted = await client.GetDeletedSecretAsync(secretName);
      return deleted.Properties.CreatedOn;
    }
    catch (RequestFailedException ex) when (ex.Status == 404)
    {
      return null;
    }
  }

  public async Task<SecretChange> UpsertSecretWithTags(string vaultUri, string secretName, string valueIfNew, string contentType,
    List<KeyValuePair<string, string>> tags)
  {
    var client = new SecretClient(new Uri(vaultUri), credential);

    KeyVaultSecret existing;
    try
    {
      existing = await client.GetSecretAsync(secretName);
    }
    catch (RequestFailedException ex) when (ex.Status == 404)
    {
      return await CreateAsync(client, secretName, valueIfNew, contentType, tags);
    }

    // The value is left alone: it may already hold the partner's own credentials.
    var previousTags = new Dictionary<string, string>(existing.Properties.Tags);
    await UpdateTagsAsync(client, existing.Properties, tags);
    return new SecretChange(Created: false, previousTags);
  }

  public async Task UndoSecretChange(string vaultUri, string secretName, SecretChange change)
  {
    var client = new SecretClient(new Uri(vaultUri), credential);

    if (change.Created)
    {
      // Waits for the delete, so that a redelivered message can recover the secret instead of colliding with it.
      var delete = await client.StartDeleteSecretAsync(secretName);
      await delete.WaitForCompletionAsync();
      return;
    }

    var secret = await client.GetSecretAsync(secretName);
    secret.Value.Properties.Tags.Clear();
    foreach (var (key, value) in change.PreviousTags)
      secret.Value.Properties.Tags[key] = value;
    await client.UpdateSecretPropertiesAsync(secret.Value.Properties);
  }

  private static async Task<SecretChange> CreateAsync(SecretClient client, string secretName, string value, string contentType,
    List<KeyValuePair<string, string>> tags)
  {
    var secret = new KeyVaultSecret(secretName, value) { Properties = { ContentType = contentType } };
    foreach (var (key, tagValue) in tags)
      secret.Properties.Tags[key] = tagValue;

    try
    {
      await client.SetSecretAsync(secret);
    }
    catch (RequestFailedException ex) when (ex.Status == 409 && ex.ErrorCode == "ObjectIsDeletedButRecoverable")
    {
      // An earlier attempt created the secret and its rollback deleted it. Soft delete keeps the name occupied.
      var recover = await client.StartRecoverDeletedSecretAsync(secretName);
      await recover.WaitForCompletionAsync();
      await UpdateTagsAsync(client, recover.Value, tags);
    }

    return new SecretChange(Created: true, new Dictionary<string, string>());
  }

  private static async Task UpdateTagsAsync(SecretClient client, SecretProperties properties,
    List<KeyValuePair<string, string>> tags)
  {
    foreach (var (key, value) in tags)
      properties.Tags[key] = value;
    await client.UpdateSecretPropertiesAsync(properties);
  }
}
