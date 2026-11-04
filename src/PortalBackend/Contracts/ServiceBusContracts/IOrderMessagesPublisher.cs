using Messaging;

namespace Contracts.ServiceBusContracts;

public interface IOrderMessagesPublisher
{
  Task PublishOrderCreatedAsync(OrderCreatedMessage message, CancellationToken ct);
}
