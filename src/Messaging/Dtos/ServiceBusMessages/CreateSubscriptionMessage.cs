namespace Messaging.Dtos.ServiceBusMessages;

public record CreateSubscriptionMessage(
  Guid OrderId,
  string IntegrationName,
  string PartnerName,
  IReadOnlyList<ApimEnvironmentName> Environments,
  string RequestedBy);
