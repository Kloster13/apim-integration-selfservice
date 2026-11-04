namespace Messaging;

public record OrderCreatedMessage(Guid OrderId, string RequestedBy, string Message);
