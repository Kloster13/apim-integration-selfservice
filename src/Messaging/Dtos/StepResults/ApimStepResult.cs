namespace Messaging.Dtos.StepResults;

public record ApimStepResult(List<ApimSubscriptionResult> Results);

public record ApimSubscriptionResult(ApimEnvironmentName Environment,string ApimSubscriptionName, string DisplayName, string ApiProduct);
