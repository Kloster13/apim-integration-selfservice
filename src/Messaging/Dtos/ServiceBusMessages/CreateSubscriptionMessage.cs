namespace Messaging.Dtos.ServiceBusMessages;

/// <param name="OrderCreatedAt">
/// When the order was placed. A subscription that already exists and was created after this time was created by this
/// order on an earlier delivery of the message.
/// </param>
public record CreateSubscriptionMessage(
  Guid OrderId,
  string IntegrationName,
  string PartnerName,
  IReadOnlyList<ApimEnvironmentName> Environments,
  string RequestedBy,
  DateTimeOffset OrderCreatedAt);
