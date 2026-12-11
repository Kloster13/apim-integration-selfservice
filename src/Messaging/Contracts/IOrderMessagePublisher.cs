using Messaging.Dtos;

namespace Messaging.Contracts;

public interface IOrderMessagePublisher
{
  /// <summary>Publishes <paramref name="payload"/> as JSON on the self-service topic with the given event type.</summary>
  Task PublishAsync<T>(
    string eventType,
    T payload,
    string? messageId = null,
    IDictionary<string, object>? extraProperties = null,
    CancellationToken ct = default);
}
