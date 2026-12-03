namespace Messaging.Dtos.StepResults;

public record ApimStepResult(List<ApimSubscriptionResult> Results);

public record ApimSubscriptionResult(ApimEnvironmentName Environment,string ApimSubscriptionId, string SubscriptionName, string ApiProduct);
