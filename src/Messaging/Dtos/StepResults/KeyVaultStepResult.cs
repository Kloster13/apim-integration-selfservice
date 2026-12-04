namespace Messaging.Dtos.StepResults;

public record KeyVaultStepResult(List<KeyVaultResult> Results);

public record KeyVaultResult(ApimEnvironmentName Environment,string KeyName,List<KeyValuePair<string,string>> TagsSet);
