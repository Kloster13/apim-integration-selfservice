using System.Text.Json;
using Entities;
using Entities.Enums;
using Messaging.Dtos;
using Messaging.Dtos.StepResults;
using Services;

namespace PortalBackend.Tests.TestData;

/// <summary>Orders with the three 3PL steps (apim, entra-id, key-vault) in a chosen state.</summary>
public static class TestOrders
{
  public const string RequestedBy = "user@example.com";
  public const string SubscriptionName = "3PL-AcmeLogistics";
  public const string PartnerId = "PL02_3PL";

  public static readonly DateTimeOffset CreatedAt = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  /// <param name="steps">Status of the apim, entra-id and key-vault steps. Defaults to apim in progress.</param>
  /// <param name="updatedAt">When every step last changed. Defaults to now.</param>
  public static Order ThreePl(
    OrderStatus status = OrderStatus.InProgress,
    StepStatus[]? steps = null,
    DateTimeOffset? updatedAt = null)
  {
    var statuses = steps ?? [StepStatus.InProgress, StepStatus.Received, StepStatus.Received];
    var order = new Order
    {
      Id = Guid.NewGuid(),
      IntegrationTypeId = IntegrationTypeIds.ThreePl,
      IntegrationType = new IntegrationType { Id = IntegrationTypeIds.ThreePl, Name = TestFlows.TypeName, Description = "3PL" },
      RequestedBy = RequestedBy,
      PartnerName = "Acme Logistics",
      CreatedAt = CreatedAt,
      Status = status,
      Answers =
      {
        new OrderAnswer { QuestionId = QuestionIds.ThreePlPartnerName, QuestionText = "Company name?", Value = "Acme Logistics" },
        new OrderAnswer { QuestionId = QuestionIds.ThreePlPartnerId, QuestionText = "PartnerID?", Value = PartnerId }
      }
    };

    string[] names = [OrderStepCatalog.Apim, OrderStepCatalog.EntraId, OrderStepCatalog.KeyVault];
    for (var i = 0; i < names.Length; i++)
    {
      order.Steps.Add(new OrderStep
      {
        Id = Guid.NewGuid(),
        OrderId = order.Id,
        Order = order,
        ServiceName = names[i],
        StepOrder = i + 1,
        Status = statuses[i],
        UpdatedAt = updatedAt ?? DateTimeOffset.UtcNow
      });
    }

    return order;
  }

  public static OrderStep Step(this Order order, string serviceName) =>
    order.Steps.Single(s => s.ServiceName == serviceName);

  public static string ApimResultJson(params ApimEnvironmentName[] environments) =>
    JsonSerializer.Serialize(new ApimStepResult(environments
      .Select(e => new ApimSubscriptionResult(e, SubscriptionName, "Acme Logistics", "3pl-product"))
      .ToList()), JsonOptions);

  public static string KeyVaultResultJson(params ApimEnvironmentName[] environments) =>
    JsonSerializer.Serialize(new KeyVaultStepResult(environments
      .Select(e => new KeyVaultResult(e, SubscriptionName,
        [new("PartnerID", PartnerId), new("SystemID", "SBX")]))
      .ToList()), JsonOptions);
}
