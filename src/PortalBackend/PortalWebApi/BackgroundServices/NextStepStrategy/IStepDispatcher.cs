using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;

namespace PortalWebApi.BackgroundServices.NextStepStrategy;

public interface IStepDispatcher
{
  /// <summary>Publishes the command that starts the next step after <paramref name="completed"/>.</summary>
  Task DispatchNextStepAsync(IOrderMessagePublisher publisher, OrderStepUpdated completed, string nextService, CancellationToken ct);
}
