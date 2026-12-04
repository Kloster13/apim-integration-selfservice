using System.Text.Json;
using Azure;
using key_vault_service_worker.Clients;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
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

  /// <param name="deliveryCount">How many times Service Bus has delivered this message, starting at 1.</param>
  /// <exception cref="TransientStepException">
  /// A temporary failure on a delivery that is not the last one. The caller must abandon the message so it is
  /// delivered again. Anything already changed has been rolled back.
  /// </exception>
  public async Task HandleTagRegistrationAsync(RegisterPartnerTagsMessage message, int deliveryCount,
    CancellationToken ct)
  {
    KeyVaultStepResult result;
    try
    {
      result = await RegisterTagsAsync(message);
    }
    catch (Exception e) when (e is not OperationCanceledException && IsTransient(e)
                              && deliveryCount < options.Value.MaxDeliveryCount)
    {
      logger.LogWarning(e, "Order {OrderId}: step {Step} hit a temporary failure on delivery {Delivery} of {Max}, retrying",
        message.OrderId, ServiceName, deliveryCount, options.Value.MaxDeliveryCount);
      throw new TransientStepException(e);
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

    // 1) Resolve configuration for every environment before anything is changed.
    var targets = new List<(ApimEnvironmentName Env, ApimEnvironment Config, string KeyName)>();
    foreach (var env in message.Environments)
    {
      if (!options.Value.Environments.TryGetValue(env, out var config))
        throw new BusinessException($"APIM environment '{env}' is not configured.");
      targets.Add((env, config, $"{message.ApimSubscriptionName}-{env}"));
    }

    // 2) Set the tags. If one environment fails, the ones already changed get their old tags back.
    var changed = new List<(ApimEnvironmentName Env, ApimEnvironment Config, string KeyName,
      IReadOnlyDictionary<string, string> PreviousTags)>();
    try
    {
      foreach (var (env, config, keyName) in targets)
      {
        var previousTags = await keyVaultClient.SetSecretTags(config.VaultURI, keyName, message.Tags);
        changed.Add((env, config, keyName, previousTags));
        toReturn.Results.Add(new KeyVaultResult(env, keyName, message.Tags));
      }
    }
    catch
    {
      await RollbackAsync(changed, message.OrderId);
      throw; // the original error is what gets reported to the portal
    }

    return toReturn;
  }

  private async Task RollbackAsync(
    List<(ApimEnvironmentName Env, ApimEnvironment Config, string KeyName,
      IReadOnlyDictionary<string, string> PreviousTags)> changed, Guid orderId)
  {
    foreach (var (env, config, keyName, previousTags) in changed)
    {
      try
      {
        await keyVaultClient.RestoreSecretTags(config.VaultURI, keyName, previousTags);
      }
      catch (Exception e)
      {
        // Must not hide the original error. The tags need manual cleanup, so make that visible.
        logger.LogError(e,
          "Order {OrderId}: rollback failed, tags on secret {KeyName} must be restored manually in environment {Env}",
          orderId, keyName, env);
      }
    }
  }

  private static bool IsTransient(Exception e) => e switch
  {
    RequestFailedException { Status: 408 or 429 or >= 500 } => true,
    HttpRequestException => true,
    TimeoutException => true,
    _ => false
  };

  private class BusinessException(string message) : Exception(message);
}
