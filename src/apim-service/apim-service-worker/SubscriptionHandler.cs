using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using apim_service.Clients;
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
  IOptions<ApimOptions> options,
  ILogger<SubscriptionHandler> logger)
{
  private const string ServiceName = "apim-service";
  private const int MaxSidLength = 80;

  // camelCase, so results from different workers look the same
  private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

  public async Task HandleCreateSubscriptionAsync(CreateSubscriptionMessage message, CancellationToken ct)
  {
    ApimStepResult result;
    try
    {
      result = await CreateSubscriptionAsync(message);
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

  private async Task<ApimStepResult> CreateSubscriptionAsync(CreateSubscriptionMessage message)
  {
    Console.WriteLine($"Requested by: {message.RequestedBy}, OrderId: {message.OrderId}");
    var sid = BuildSid(message.IntegrationName, message.PartnerName);
    foreach (var env in message.Environments)
    {
      if (!options.Value.Environments.TryGetValue(env, out var config) || !config.IsComplete)
        throw new BusinessException($"APIM environment '{env}' is not configured.");

      if (!config.Products.TryGetValue(message.IntegrationName, out var productId)
          || string.IsNullOrWhiteSpace(productId))
        throw new BusinessException(
          $"No APIM product configured for integration '{message.IntegrationName}' in environment '{env}'.");

      await azureClient.CreateSubscription(
        subscriptionId: config.SubscriptionId,
        resourceGroupName: config.ResourceGroupName,
        serviceName: config.ServiceName,
        productId: productId,
        sid: sid);
    }

    return new ApimStepResult("testsubis", sid, "testapiproduct");
  }
  
  private static string BuildSid(string integrationName, string partnerName)
  {
    var partner = Slugify(partnerName);
    if (partner.Length == 0)
      throw new BusinessException($"Partner name '{partnerName}' cannot be turned into a valid subscription id.");

    var sid = $"{Slugify(integrationName)}-{partner}".Trim('-');
    return sid.Length > MaxSidLength ? sid[..MaxSidLength].TrimEnd('-') : sid;
  }

  private static string Slugify(string value)
  {
    var decomposed = value.Trim().ToLowerInvariant()
      .Normalize(NormalizationForm.FormD);

    var sb = new StringBuilder(decomposed.Length);
    foreach (var c in decomposed)
    {
      if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
        continue; // drops the accent from e.g. é -> e
      sb.Append(c is >= 'a' and <= 'z' or >= '0' and <= '9' ? c : '-');
    }

    return Regex.Replace(sb.ToString(), "-{2,}", "-").Trim('-');
  }

  private class BusinessException(string message) : Exception(message);
}
