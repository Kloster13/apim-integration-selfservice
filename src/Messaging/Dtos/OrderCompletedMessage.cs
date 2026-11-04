namespace Messaging.Dtos;

public record OrderCompletedMessage(Guid OrderId, string RequestedBy, string IntegrationName);
