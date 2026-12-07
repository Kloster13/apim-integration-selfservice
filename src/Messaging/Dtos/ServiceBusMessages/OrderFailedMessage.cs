namespace Messaging.Dtos.ServiceBusMessages;

/// <param name="ErrorCode">A fixed code, see StepErrorCodes.</param>
/// <param name="UserMessage">Written in advance and safe to show to the partner.</param>
public record OrderFailedMessage(Guid OrderId, string RequestedBy, string ServiceName, string ErrorCode, string UserMessage);
