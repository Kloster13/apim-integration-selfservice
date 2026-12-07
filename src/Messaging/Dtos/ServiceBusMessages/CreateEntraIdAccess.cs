namespace Messaging.Dtos.ServiceBusMessages;

public record CreateEntraIdAccess(  Guid OrderId,
  string IntegrationName,
  string RequestedBy);
