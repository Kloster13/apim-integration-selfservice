namespace Services.Dtos;

public record OrderStatusDto(
  Guid Id,
  string IntegrationName,
  string RequestedBy,
  string PartnerName,
  DateTimeOffset CreatedAt,
  string Status,
  List<OrderStepStatus> Steps);

public record OrderStepStatus(
  Guid Id,
  int StepOrder,
  string ServiceName,
  string DisplayName,
  string? Description,
  string Status,
  string? ErrorUserMessage);
