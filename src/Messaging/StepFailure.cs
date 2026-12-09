namespace Messaging;

/// <summary>
/// A failure a worker knows about and has written a user-facing text for. Anything else a worker catches is reported
/// with a generic text, so details from Azure or from the configuration never reach the end user.
/// </summary>
/// <param name="code">A fixed code, see <see cref="StepErrorCodes"/>.</param>
/// <param name="userMessage">Written in advance. Must not contain environment names, ids, keys or other internals.</param>
/// <param name="technicalMessage">For the worker's log only. Never sent to the portal.</param>
public class StepException(string code, string userMessage, string technicalMessage) : Exception(technicalMessage)
{
  public string Code { get; } = code;
  public string UserMessage { get; } = userMessage;
}

public static class StepErrorCodes
{
  public const string ConfigMissing = "CONFIG_MISSING";
  public const string AlreadyExists = "ALREADY_EXISTS";
  public const string InvalidPartnerName = "INVALID_PARTNER_NAME";
  public const string TemporaryFailure = "TEMPORARY_FAILURE";
  public const string Timeout = "TIMEOUT";
  public const string Unexpected = "UNEXPECTED";
}

public static class StepErrorMessages
{
  public const string ConfigMissing =
    "The order could not be completed because of a configuration problem. Contact support and quote the order number.";

  public const string AlreadyExists =
    "An integration for this partner already exists. Contact support and quote the order number.";

  public const string InvalidPartnerName = "The partner name cannot be used. Correct the name and try again.";

  public const string TemporaryFailure =
    "The order could not be completed right now. Try again later, or contact support and quote the order number.";

  public const string Timeout =
    "The order could not be completed because a step did not finish in time. Contact support and quote the order number.";

  public const string Unexpected =
    "Something went wrong while processing the order. Contact support and quote the order number.";
}

public static class StepFailure
{
  /// <summary>
  /// Turns whatever a worker caught into a code and a text that is safe to show. Only a <see cref="StepException"/>
  /// gets a specific text. Everything else, Azure errors included, gets a generic one.
  /// </summary>
  public static (string Code, string UserMessage) Classify(Exception e, bool isTransient) => e switch
  {
    StepException s => (s.Code, s.UserMessage),
    _ when isTransient => (StepErrorCodes.TemporaryFailure, StepErrorMessages.TemporaryFailure),
    _ => (StepErrorCodes.Unexpected, StepErrorMessages.Unexpected)
  };
}
