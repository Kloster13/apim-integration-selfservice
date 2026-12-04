using System.Text.Json;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;

namespace PortalWebApi.BackgroundServices.NextStepStrategy;

public class KeyVaultStepStrategy : IStepDispatcher
{
  public async Task DispatchNextStepAsync(IOrderMessagePublisher publisher,OrderStepUpdated completed, string nextService, CancellationToken ct)
  {
    var apim = completed.Result?.Deserialize<ApimStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    if (apim is null || apim.Results.Count == 0) return;

    var message = new RegisterPartnerTagsMessage(
      completed.OrderId,
      completed.RequestedBy,
      apim.Results.Select(r => r.Environment).ToList(),
      apim.Results[0].ApimSubscriptionName,
      new List<KeyValuePair<string, string>>()); //TODO!

    await publisher.PublishAsync(ServiceBusPublisher.EventTypes.RegisterPartnerTags, message, ct: ct);
  }
}
