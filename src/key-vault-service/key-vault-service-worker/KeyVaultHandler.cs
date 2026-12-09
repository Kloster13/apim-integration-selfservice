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

  // The partner's own credentials are not collected (US13), so a new secret starts with a placeholder.
  private const string PlaceholderSecretValue = "PROVIDE_CLIENT_SECRET_HERE";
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
      // The technical text stays in the log. The portal only gets a code and a text written in advance.
      var (code, userMessage) = StepFailure.Classify(e, IsTransient(e));
      logger.LogError(e, "Order {OrderId}: step {Step} failed with {ErrorCode}", message.OrderId, ServiceName, code);
      await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepFailed,
        new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: false,
          ErrorCode: code, UserMessage: userMessage), ct: ct);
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
        throw new StepException(StepErrorCodes.ConfigMissing, StepErrorMessages.ConfigMissing,
          $"APIM environment '{env}' is not configured.");
      // The partner secret is named after the subscription. The APIM key secret has the environment as a suffix,
      // so the two never share a name when they sit in the same vault.
      targets.Add((env, config, message.ApimSubscriptionName));
    }

    // 2) Make sure no environment holds a partner secret that belongs to something else, before anything is changed.
    // A secret created after the order was placed was created by this order on an earlier delivery.
    foreach (var (env, config, keyName) in targets)
    {
      var createdOn = await keyVaultClient.GetCreatedOnAsync(config.VaultURI, keyName);
      if (createdOn is { } created && !CreatedByThisOrder(created, message.OrderCreatedAt))
        throw new StepException(StepErrorCodes.AlreadyExists, StepErrorMessages.AlreadyExists,
          $"Secret '{keyName}' already exists in environment '{env}' and was created before the order.");
    }

    // 3) Create or tag the partner secret. If one environment fails, the ones already changed are undone.
    var changed = new List<(ApimEnvironmentName Env, ApimEnvironment Config, string KeyName, SecretChange Change)>();
    try
    {
      foreach (var (env, config, keyName) in targets)
      {
        // SystemID belongs to the environment, so it comes from this worker's config and not from the order.
        var tags = new List<KeyValuePair<string, string>>(message.Tags);
        if (!string.IsNullOrWhiteSpace(config.SystemID))
          tags.Add(new KeyValuePair<string, string>("SystemID", config.SystemID));

        var change = await keyVaultClient.UpsertSecretWithTags(config.VaultURI, keyName, PlaceholderSecretValue,
          ContentType(message.PartnerId), tags);
        changed.Add((env, config, keyName, change));
        toReturn.Results.Add(new KeyVaultResult(env, keyName, tags));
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
    List<(ApimEnvironmentName Env, ApimEnvironment Config, string KeyName, SecretChange Change)> changed,
    Guid orderId)
  {
    foreach (var (env, config, keyName, change) in changed)
    {
      try
      {
        await keyVaultClient.UndoSecretChange(config.VaultURI, keyName, change);
      }
      catch (Exception e)
      {
        // Must not hide the original error. The secret needs manual cleanup, so make that visible.
        logger.LogError(e,
          "Order {OrderId}: rollback failed, secret {KeyName} must be cleaned up manually in environment {Env}",
          orderId, keyName, env);
      }
    }
  }

  // Tolerates a clock on the portal that runs ahead of Key Vault's.
  private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

  // A message without an order time (sent before the field existed) never claims an existing secret.
  private static bool CreatedByThisOrder(DateTimeOffset createdOn, DateTimeOffset orderCreatedAt) =>
    orderCreatedAt != default && createdOn >= orderCreatedAt - ClockSkew;

  // 3PL:PartnerID:PL02-3PL. The tag keeps the underscore (PL02_3PL), the content type has a hyphen.
  private static string ContentType(string partnerId) => $"3PL:PartnerID:{partnerId.Replace('_', '-')}";

  private static bool IsTransient(Exception e) => e switch
  {
    RequestFailedException { Status: 408 or 429 or >= 500 } => true,
    HttpRequestException => true,
    TimeoutException => true,
    _ => false
  };
}
