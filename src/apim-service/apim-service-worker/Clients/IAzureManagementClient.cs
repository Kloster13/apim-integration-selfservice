namespace apim_service.Clients;

public interface IAzureManagementClient
{
  /// <summary>Creates the APIM subscription on the product and returns it as Azure has it.</summary>
  /// <summary>Creates the APIM subscription on the product and returns it as Azure has it.</summary>
  Task<CreatedSubscription> CreateSubscription(string azureSubscriptionId, string resourceGroupName, string serviceName,
    string productId, string subscriptionName);

  /// <summary>The APIM subscription as Azure has it, or null if it does not exist in the given service.</summary>
  Task<CreatedSubscription?> GetSubscription(string azureSubscriptionId, string resourceGroupName, string serviceName,
    string subscriptionName);

  /// <summary>Deletes the APIM subscription. A subscription that is already gone counts as deleted.</summary>
  Task DeleteSubscription(string azureSubscriptionId, string resourceGroupName, string serviceName, string subscriptionName);

  /// <summary>Reads the primary key of the subscription (via listSecrets). The value is a secret: never log it.</summary>
  Task<string> GetPrimaryKey(string azureSubscriptionId, string resourceGroupName, string serviceName, string subscriptionName);
}

/// <summary>An APIM subscription as Azure returned it, after creating it or when reading it.</summary>
public record CreatedSubscription(string Name, string DisplayName, string State, DateTimeOffset? CreatedDate, string Scope);
