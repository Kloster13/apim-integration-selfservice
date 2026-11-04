namespace Messaging.Dtos;

public record OrderCreatedMessage(Guid OrderId, string RequestedBy, string Message);
