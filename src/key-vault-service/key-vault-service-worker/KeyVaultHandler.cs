using System.Text.Json;
using key_vault_service_worker.Clients;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Microsoft.Extensions.Options;

namespace key_vault_service_worker;

public class KeyVaultHandler(
  IOrderMessagePublisher publisher,
  IKeyVaultClient keyVaultClient,
  IOptions<KeyVaultOptions> options,
  ILogger<KeyVaultHandler> logger)
{
  private const string ServiceName = "key-vault-service";
  private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

  public async Task HandleTagRegistrationAsync(RegisterPartnerTagsMessage message, CancellationToken ct)
  {
    KeyVaultStepResult result;
    try
    {
      result = await RegisterTagsAsync(message);
    }
    catch (Exception e) when (e is not OperationCanceledException)
    {
      // Every failure is reported to the portal as StepFailed, so the order does not hang in InProgress.
      // Cancellation is left out: it means the worker is shutting down, not that the step failed.
      logger.LogError(e, "Order {OrderId}: step {Step} failed", message.OrderId, ServiceName);
      await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepFailed,
        new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: false,
          ErrorMessage: e.Message), ct: ct);
      return;
    }

    await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepCompleted,
      new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: true,
        Result: JsonSerializer.SerializeToElement(result, ResultJsonOptions)),
      ct: ct);
  }

  private async Task<KeyVaultStepResult> RegisterTagsAsync(RegisterPartnerTagsMessage message)
  {
    logger.LogInformation($"Requested by: {message.RequestedBy}, OrderId: {message.OrderId}");
    var toReturn = new KeyVaultStepResult([]);
    foreach (var env in message.Environments)
    {
      if (!options.Value.Environments.TryGetValue(env, out var config))
        throw new BusinessException($"APIM environment '{env}' is not configured.");
      var apimSubWithEnv = $"{message.ApimSubscriptionName}-{env}";
      await keyVaultClient.SetSecretTags(config.VaultURI, apimSubWithEnv);
      toReturn.Results.Add(new KeyVaultResult(env, "testtag"));
    }

    return toReturn;
  }

  private class BusinessException(string message) : Exception(message);
}
