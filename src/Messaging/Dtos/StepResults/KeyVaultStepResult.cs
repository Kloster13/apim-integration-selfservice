namespace Messaging.Dtos.StepResults;

public record KeyVaultStepResult(List<KeyVaultResult> Results);

public record KeyVaultResult(ApimEnvironmentName Environment,string Tag);
