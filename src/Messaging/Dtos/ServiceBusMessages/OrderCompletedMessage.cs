namespace Messaging.Dtos.ServiceBusMessages;

public record OrderCompletedMessage(Guid OrderId, string RequestedBy, string IntegrationName);
