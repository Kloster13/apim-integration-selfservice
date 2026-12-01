namespace apim_service.Clients;

public interface IAzureManagementClient
{
  Task<CreatedSubscription> CreateSubscription(string subscriptionId, string resourceGroupName, string serviceName,
    string productId, string sid);

  /// <summary>True if the APIM subscription already exists in the given service.</summary>
  Task<bool> SubscriptionExists(string subscriptionId, string resourceGroupName, string serviceName, string sid);

  /// <summary>Deletes the APIM subscription. A subscription that is already gone counts as deleted.</summary>
  Task DeleteSubscription(string subscriptionId, string resourceGroupName, string serviceName, string sid);
}

/// <summary>The APIM subscription as Azure returned it after creation.</summary>
public record CreatedSubscription(string Name, string DisplayName);
