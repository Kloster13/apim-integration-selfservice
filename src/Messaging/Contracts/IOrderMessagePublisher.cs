using Messaging.Dtos;

namespace Messaging.Contracts;

public interface IOrderMessagePublisher
{
  Task PublishAsync<T>(string topicKey, T message, CancellationToken ct);
}
