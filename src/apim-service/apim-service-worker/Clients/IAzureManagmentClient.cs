namespace apim_service.Clients;

public interface IAzureManagementClient
{
  Task CreateSubscription(string subscriptionId, string resourceGroupName,string serviceName, string productId, string sid);
}
