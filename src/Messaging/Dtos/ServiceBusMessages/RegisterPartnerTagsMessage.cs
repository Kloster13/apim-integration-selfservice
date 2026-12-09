namespace Messaging.Dtos.ServiceBusMessages;

/// <param name="OrderCreatedAt">
/// When the order was placed. A partner secret that already exists and was created after this time was created by this
/// order on an earlier delivery of the message.
/// </param>
public record RegisterPartnerTagsMessage(
  Guid OrderId,
  string RequestedBy,
  IReadOnlyList<ApimEnvironmentName> Environments,
  string ApimSubscriptionName,
  string PartnerId,
  List<KeyValuePair<string,string>> Tags,
  DateTimeOffset OrderCreatedAt);
