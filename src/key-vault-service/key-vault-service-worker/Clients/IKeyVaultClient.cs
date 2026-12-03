namespace key_vault_service_worker.Clients;

public interface IKeyVaultClient
{
  Task SetSecretTags(string vaultUri, string subscriptionId);
}
