namespace apim_service.Clients;

public interface IAzureManagementClient
{
  Task<CreatedSubscription> CreateSubscription(string azureSubscriptionId, string resourceGroupName, string serviceName,
    string productId, string subscriptionName);

  /// <summary>True if the APIM subscription already exists in the given service.</summary>
  Task<bool> SubscriptionExists(string azureSubscriptionId, string resourceGroupName, string serviceName, string subscriptionName);

  /// <summary>Deletes the APIM subscription. A subscription that is already gone counts as deleted.</summary>
  Task DeleteSubscription(string azureSubscriptionId, string resourceGroupName, string serviceName, string subscriptionName);

  /// <summary>Reads the primary key of the subscription (via listSecrets). The value is a secret: never log it.</summary>
  Task<string> GetPrimaryKey(string azureSubscriptionId, string resourceGroupName, string serviceName, string subscriptionName);
}

/// <summary>The APIM subscription as Azure returned it after creation.</summary>
public record CreatedSubscription(string Name, string DisplayName, string State, DateTimeOffset? CreatedDate, string Scope);
