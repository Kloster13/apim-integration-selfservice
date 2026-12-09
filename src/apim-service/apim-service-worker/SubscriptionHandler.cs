using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using apim_service.Clients;
using Azure;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Microsoft.Extensions.Options;

namespace apim_service;

public class SubscriptionHandler(
  IOrderMessagePublisher publisher,
  IAzureManagementClient azureClient,
  IKeyVaultClient keyVaultClient,
  IOptions<ApimOptions> options,
  ILogger<SubscriptionHandler> logger)
{
  private const string ServiceName = "apim-service";
  private const int MaxSubscriptionNameLength = 80;

  // camelCase, so results from different workers look the same
  private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

  /// <param name="deliveryCount">How many times Service Bus has delivered this message, starting at 1.</param>
  /// <exception cref="TransientStepException">
  /// A temporary failure on a delivery that is not the last one. The caller must abandon the message so it is
  /// delivered again. Anything already created has been rolled back.
  /// </exception>
  public async Task HandleCreateSubscriptionAsync(CreateSubscriptionMessage message, int deliveryCount,
    CancellationToken ct)
  {
    ApimStepResult result;
    try
    {
      result = await CreateSubscriptionAsync(message);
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

  private async Task<ApimStepResult> CreateSubscriptionAsync(CreateSubscriptionMessage message)
  {
    logger.LogInformation($"Requested by: {message.RequestedBy}, OrderId: {message.OrderId}");
    var subscriptionName = BuildSubscriptionName(message.IntegrationName, message.PartnerName);
    var toReturn = new ApimStepResult([]);

    // 1) Resolve configuration for every environment before anything is created.
    var targets = new List<(ApimEnvironmentName Env, ApimEnvironment Config, string ProductId)>();
    foreach (var env in message.Environments)
    {
      if (!options.Value.Environments.TryGetValue(env, out var config) || !config.IsComplete)
        throw new StepException(StepErrorCodes.ConfigMissing, StepErrorMessages.ConfigMissing,
          $"APIM environment '{env}' is not configured.");

      if (!config.Products.TryGetValue(message.IntegrationName, out var productId)
          || string.IsNullOrWhiteSpace(productId))
        throw new StepException(StepErrorCodes.ConfigMissing, StepErrorMessages.ConfigMissing,
          $"No APIM product configured for integration '{message.IntegrationName}' in environment '{env}'.");

      targets.Add((env, config, productId));
    }

    // 2) Fail before creating anything if the subscription already exists in any environment, unless this order
    // created it on an earlier delivery of the same message (see CreatedByThisOrder).
    var createdBefore = new Dictionary<ApimEnvironmentName, CreatedSubscription>();
    foreach (var (env, config, productId) in targets)
    {
      var existing = await azureClient.GetSubscription(config.AzureSubscriptionId, config.ResourceGroupName,
        config.ServiceName, subscriptionName);
      if (existing is null)
        continue;

      if (!CreatedByThisOrder(existing, productId, message.OrderCreatedAt))
        throw new StepException(StepErrorCodes.AlreadyExists, StepErrorMessages.AlreadyExists,
          $"APIM subscription '{subscriptionName}' already exists in environment '{env}'.");

      logger.LogInformation(
        "Order {OrderId}: subscription {SubscriptionName} in {Env} was created by this order on an earlier delivery",
        message.OrderId, subscriptionName, env);
      createdBefore[env] = existing;
    }

    // 3) Create. If one environment fails, the ones created in this run are removed again. A subscription from an
    // earlier delivery is not created again, but its key is still saved, in case that delivery stopped before it.
    var createdTargets = new List<(ApimEnvironmentName Env, ApimEnvironment Config)>();
    try
    {
      foreach (var (env, config, productId) in targets)
      {
        if (!createdBefore.TryGetValue(env, out var created))
        {
          created = await azureClient.CreateSubscription(
            azureSubscriptionId: config.AzureSubscriptionId,
            resourceGroupName: config.ResourceGroupName,
            serviceName: config.ServiceName,
            productId: productId,
            subscriptionName: subscriptionName);

          // Registered right away, so a failure in the key or secret step below still rolls the subscription back.
          createdTargets.Add((env, config));
        }

        var secretName = $"{subscriptionName}-{env.ToString()}";
        var primaryKey =
          await azureClient.GetPrimaryKey(config.AzureSubscriptionId, config.ResourceGroupName, config.ServiceName, subscriptionName);
        await keyVaultClient.SetSecretAsync(config.VaultURI, secretName, primaryKey, BuildSecretTags(created, productId));

        toReturn.Results.Add(new ApimSubscriptionResult(env, created.Name, created.DisplayName, productId));
      }
    }
    catch
    {
      await RollbackAsync(createdTargets, subscriptionName, message.OrderId);
      throw; // the original error is what gets reported to the portal
    }

    return toReturn;
  }

  // Allows for the clock in Azure being a little behind the portal's, where the order time comes from.
  private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

  /// <summary>
  /// An existing subscription is this order's own when it was created after the order was placed and is on the
  /// product this order asks for. One created earlier belongs to someone else, as does one with no created date.
  /// A message without the order time (sent before the field existed) never claims a subscription.
  /// </summary>
  private static bool CreatedByThisOrder(CreatedSubscription existing, string productId, DateTimeOffset orderCreatedAt) =>
    orderCreatedAt != default
    && existing.CreatedDate is { } createdDate
    && createdDate >= orderCreatedAt - ClockSkew
    && existing.Scope.EndsWith($"/products/{productId}", StringComparison.OrdinalIgnoreCase);

  // The tags the existing APIM secrets carry. Owner is not set: the subscription is created without an owner.
  private static Dictionary<string, string> BuildSecretTags(CreatedSubscription created, string productId)
  {
    var tags = new Dictionary<string, string>
    {
      ["IsRelevant"] = "Y",
      ["DaystoExpire"] = "365",
      ["SubscriptionState"] = char.ToUpperInvariant(created.State[0]) + created.State[1..],
      ["DisplayName"] = created.DisplayName,
      ["ProductId"] = productId
    };

    if (!string.IsNullOrWhiteSpace(created.Scope))
      tags["Scope"] = created.Scope;
    if (created.CreatedDate is { } createdDate)
      tags["SubscriptionCreatedDate"] =
        createdDate.UtcDateTime.ToString("MM/dd/yyyy HH:mm:ss", CultureInfo.InvariantCulture);

    return tags;
  }

  private async Task RollbackAsync(
    List<(ApimEnvironmentName Env, ApimEnvironment Config)> createdTargets, string subscriptionName, Guid orderId)
  {
    foreach (var (env, config) in createdTargets)
    {
      try
      {
        await azureClient.DeleteSubscription(config.AzureSubscriptionId, config.ResourceGroupName, config.ServiceName,
          subscriptionName);
      }
      catch (Exception e)
      {
        // Must not hide the original error. The subscription needs manual cleanup, so make that visible.
        logger.LogError(e,
          "Order {OrderId}: rollback failed, APIM subscription {SubscriptionName} must be deleted manually in environment {Env}",
          orderId, subscriptionName, env);
      }
    }
  }
  // The naming convention is {Integration}-{PartnerName}, e.g. 3PL-AcmeLogistics. The name is also used for secrets in
  // Key Vault, which only allow letters, digits and hyphens, so each part is letters and digits only.
  private static string BuildSubscriptionName(string integrationName, string partnerName)
  {
    var partner = ToNamePart(partnerName);
    if (partner.Length == 0)
      throw new StepException(StepErrorCodes.InvalidPartnerName, StepErrorMessages.InvalidPartnerName,
        $"Partner name '{partnerName}' cannot be turned into a valid subscription id.");

    var subscriptionName = $"{ToNamePart(integrationName)}-{partner}".Trim('-');
    return subscriptionName.Length > MaxSubscriptionNameLength
      ? subscriptionName[..MaxSubscriptionNameLength].TrimEnd('-')
      : subscriptionName;
  }

  /// <summary>
  /// Keeps ASCII letters and digits and the case they were written in. Anything else separates words, and each word
  /// starts with a capital: "Acme logistics A/S" becomes "AcmeLogisticsAS".
  /// </summary>
  private static string ToNamePart(string value)
  {
    var decomposed = value.Normalize(NormalizationForm.FormD);

    var sb = new StringBuilder(decomposed.Length);
    var startOfWord = true;
    foreach (var c in decomposed)
    {
      if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
        continue; // drops the accent from e.g. é -> e

      if (char.IsAsciiLetterOrDigit(c))
      {
        sb.Append(startOfWord ? char.ToUpperInvariant(c) : c);
        startOfWord = false;
      }
      else
      {
        startOfWord = true;
      }
    }

    return sb.ToString();
  }

  // The management client throws HttpRequestException with the status code from APIM. A missing status code means
  // the request never got an answer (network, DNS, timeout), which is also worth another try. 4xx is not.
  private static bool IsTransient(Exception e) => e switch
  {
    HttpRequestException { StatusCode: null or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests } => true,
    HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError } => true,
    RequestFailedException { Status: 408 or 429 or >= 500 } => true,
    TimeoutException => true,
    _ => false
  };
}
