namespace Messaging.Dtos.ServiceBusMessages;

/// <summary>Sent by a worker when its step is done. <see cref="ServiceName"/> identifies the step on the order.</summary>
public record OrderStepUpdated(
  Guid OrderId,
  string RequestedBy,
  string ServiceName,
  bool Succeeded,
  string? Result = null,
  string? ErrorMessage = null);
