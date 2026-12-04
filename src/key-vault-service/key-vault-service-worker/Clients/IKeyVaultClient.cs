namespace key_vault_service_worker.Clients;

public interface IKeyVaultClient
{
  /// <summary>Sets the tags on the secret and returns the tags it had before, so the change can be undone.</summary>
  Task<IReadOnlyDictionary<string, string>> SetSecretTags(string vaultUri, string subscriptionId,
    List<KeyValuePair<string, string>> tagsToSet);

  /// <summary>Replaces the tags on the secret with exactly the given ones.</summary>
  Task RestoreSecretTags(string vaultUri, string keyName, IReadOnlyDictionary<string, string> tags);
}
