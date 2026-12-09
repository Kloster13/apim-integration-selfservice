namespace key_vault_service_worker.Clients;

/// <param name="Created">True when the secret did not exist and was created by this call.</param>
/// <param name="PreviousTags">The tags the secret had before the call. Empty when it was created.</param>
public record SecretChange(bool Created, IReadOnlyDictionary<string, string> PreviousTags);

public interface IKeyVaultClient
{
  /// <summary>
  /// When the secret was first created, or null when there is no such secret. A soft-deleted secret counts, because
  /// creating one with the same name would recover it. The secret's value is never read.
  /// </summary>
  Task<DateTimeOffset?> GetCreatedOnAsync(string vaultUri, string secretName);

  /// <summary>
  /// Makes sure the partner secret exists and has the given tags. A missing secret is created with
  /// <paramref name="valueIfNew"/> and <paramref name="contentType"/>. An existing secret keeps its value, and the given tags are added to its tags.
  /// </summary>
  Task<SecretChange> UpsertSecretWithTags(string vaultUri, string secretName, string valueIfNew, string contentType,
    List<KeyValuePair<string, string>> tags);

  /// <summary>Undoes <see cref="UpsertSecretWithTags"/>: deletes a secret it created, or restores the old tags.</summary>
  Task UndoSecretChange(string vaultUri, string secretName, SecretChange change);
}
