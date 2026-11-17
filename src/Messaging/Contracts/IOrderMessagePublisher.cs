using Messaging.Dtos;

namespace Messaging.Contracts;

public interface IOrderMessagePublisher
{
  Task PublishAsync<T>(
    string eventType,
    T payload,
    string? messageId = null,
    IDictionary<string, object>? extraProperties = null,
    CancellationToken ct = default);
}
