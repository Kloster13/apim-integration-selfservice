namespace apim_service.Clients;

public interface IKeyVaultClient
{
  /// <summary>Saves the secret with the given tags and returns its name. The value is a secret: never log it.</summary>
  Task<string> SetSecretAsync(string vaultUri, string secretName, string secretValue,
    IReadOnlyDictionary<string, string> tags);
}
