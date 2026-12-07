using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;

namespace PortalWebApi.BackgroundServices.NextStepStrategy;

public interface IStepDispatcher
{
  Task DispatchNextStepAsync(IOrderMessagePublisher publisher,OrderStepUpdated completed, string nextService, CancellationToken ct);
}
