using System.Text.Json;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;

namespace entra_id_worker;

public class EntraIdHandler(
  ILogger<EntraIdHandler> logger,
  IOrderMessagePublisher publisher)
{
  private const string ServiceName = "entra-id-service";
  private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

  /// <summary>Simulates creating the Entra ID access and publishes StepCompleted.</summary>
  /// <summary>Simulates creating the Entra ID access and publishes StepCompleted.</summary>
  public async Task HandleCreateEntraIdAsync(CreateEntraIdAccess message, CancellationToken ct)
  {
    logger.LogInformation(
      "Request for EntraID access for integration: {IntegrationName}, received by {RequestedBy} with order number: {OrderId} ",
      message.IntegrationName,
      message.RequestedBy, message.OrderId);
    logger.LogInformation("EntraId access created for {OrderId}", message.OrderId);

    var stepResult = new EntraIdStepResult("Simulated success");

    await publisher.PublishAsync(ServiceBusPublisher.EventTypes.StepCompleted,
      new OrderStepUpdated(message.OrderId, message.RequestedBy, ServiceName, Succeeded: true,
        Result: JsonSerializer.SerializeToElement(stepResult, ResultJsonOptions)), ct: ct);
  }
}
