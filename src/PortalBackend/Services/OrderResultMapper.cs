using System.Text.Json;
using Entities;
using Entities.Enums;
using Messaging.Dtos;
using Messaging.Dtos.StepResults;
using Services.Dtos;

namespace Services;

/// <summary>
/// Turns the stored step results of a completed order into what the partner may see, grouped by environment.
/// Only names and identifiers are taken over: secrets (subscription keys, client secrets) are never stored in a step
/// result and are never read here.
/// </summary>
public static class OrderResultMapper
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private const string PartnerIdTag = "PartnerID";

  /// <summary>The results of a completed order grouped by environment. Empty for any other status.</summary>
  /// <summary>The results of a completed order grouped by environment. Empty for any other status.</summary>
  public static IReadOnlyList<EnvironmentResultDto> Map(Order order)
  {
    if (order.Status != OrderStatus.Completed)
      return [];

    // Environments in the order they first appear; items per environment in step order.
    var groups = new List<(ApimEnvironmentName Environment, List<ResultItemDto> Items)>();

    void Add(ApimEnvironmentName environment, string label, string? value)
    {
      if (string.IsNullOrWhiteSpace(value))
        return;
      var index = groups.FindIndex(g => g.Environment == environment);
      if (index == -1)
      {
        groups.Add((environment, []));
        index = groups.Count - 1;
      }

      groups[index].Items.Add(new ResultItemDto(label, value));
    }

    foreach (var step in order.Steps.OrderBy(s => s.StepOrder))
    {
      switch (step.ServiceName)
      {
        case OrderStepCatalog.Apim:
          foreach (var result in Deserialize<ApimStepResult>(step.Result)?.Results ?? [])
          {
            Add(result.Environment, "Subscription", result.ApimSubscriptionName);
            Add(result.Environment, "API product", result.ApiProduct);
          }

          break;

        case OrderStepCatalog.KeyVault:
          foreach (var result in Deserialize<KeyVaultStepResult>(step.Result)?.Results ?? [])
          {
            var partnerId = result.TagsSet?.FirstOrDefault(t => t.Key == PartnerIdTag).Value;
            Add(result.Environment, "PartnerID", partnerId);
          }

          break;
      }
    }

    return groups
      .Select(g => new EnvironmentResultDto(DisplayName(g.Environment), g.Items))
      .ToList();
  }

  private static T? Deserialize<T>(string? json) where T : class
  {
    if (string.IsNullOrWhiteSpace(json))
      return null;
    try
    {
      return JsonSerializer.Deserialize<T>(json, JsonOptions);
    }
    catch (JsonException)
    {
      return null;
    }
  }

  private static string DisplayName(ApimEnvironmentName environment) => environment switch
  {
    ApimEnvironmentName.SB => "Sandbox",
    ApimEnvironmentName.DEV => "Development",
    ApimEnvironmentName.QA => "Test",
    ApimEnvironmentName.PROD => "Production",
    _ => environment.ToString()
  };
}
