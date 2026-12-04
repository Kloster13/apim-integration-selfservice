namespace Messaging.Dtos.ServiceBusMessages;

public record RegisterPartnerTagsMessage(
  Guid OrderId,
  string RequestedBy,
  IReadOnlyList<ApimEnvironmentName> Environments,
  string ApimSubscriptionName,
  string PartnerId,
  List<KeyValuePair<string,string>> Tags);
