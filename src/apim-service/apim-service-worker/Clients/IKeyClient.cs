namespace apim_service.Clients;

public interface IKeyVaultClient
{
  Task<string> SetSecretAsync(string vaultUri, string secretName, string secretValue);
}
