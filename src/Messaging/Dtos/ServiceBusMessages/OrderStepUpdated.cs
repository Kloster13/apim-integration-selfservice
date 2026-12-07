using System.Text.Json;

namespace Messaging.Dtos.ServiceBusMessages;

/// <summary>
/// Sent by a worker when its step is done. <see cref="ServiceName"/> identifies the step on the order.
/// <see cref="Result"/> is a nested JSON object (not a JSON string) and is stored as-is in the step's jsonb column.
/// </summary>
public record OrderStepUpdated(
  Guid OrderId,
  string RequestedBy,
  string ServiceName,
  bool Succeeded,
  JsonElement? Result = null,
  string? ErrorCode = null,
  string? UserMessage = null);
