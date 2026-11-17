namespace Messaging.Dtos.ServiceBusMessages;

public record CreateSubscriptionMessage(Guid OrderId, string RequestedBy, string Message);
