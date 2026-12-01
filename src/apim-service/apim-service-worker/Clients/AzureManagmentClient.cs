using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Core;

namespace apim_service.Clients;

public class AzureManagementClient(
  HttpClient httpClient,
  ILogger<AzureManagementClient> logger,
  TokenCredential credential) : IAzureManagementClient
{
  public async Task<CreatedSubscription> CreateSubscription(string subscriptionId, string resourceGroupName,
    string serviceName, string productId, string sid)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);

    var urlSubscription = SubscriptionUrl(subscriptionId, resourceGroupName, serviceName, sid);

    if (await SubscriptionExistsAsync(urlSubscription, token, sid))
      throw new InvalidOperationException($"APIM subscription '{sid}' already exists in '{serviceName}'.");

    var body = new
    {
      properties = new
      {
        displayName = sid,
        scope =
          $"/subscriptions/{subscriptionId}/resourceGroups/{resourceGroupName}/providers/Microsoft.ApiManagement/service/{serviceName}/products/{productId}",
        state = "active"
      }
    };
    using var message = new HttpRequestMessage(HttpMethod.Put, urlSubscription)
    {
      Content = JsonContent.Create(body)
    };
    message.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

    var response = await httpClient.SendAsync(message);
    var content = await response.Content.ReadAsStringAsync();

    // A non-success answer must not look like success: the exception reaches the handler, which reports StepFailed.
    if (!response.IsSuccessStatusCode)
      throw new HttpRequestException(
        $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when creating subscription '{sid}': {content}",
        inner: null, response.StatusCode);

    // The answer is the created subscription, so the result comes from Azure and not from what was sent.
    using var json = JsonDocument.Parse(content);
    var root = json.RootElement;
    var name = root.GetProperty("name").GetString() ?? sid;
    var displayName = root.GetProperty("properties").GetProperty("displayName").GetString() ?? name;

    logger.LogInformation("Created APIM subscription {Name} in {Service}", name, serviceName);
    return new CreatedSubscription(name, displayName);
  }

  public async Task<bool> SubscriptionExists(string subscriptionId, string resourceGroupName, string serviceName,
    string sid)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);
    return await SubscriptionExistsAsync(SubscriptionUrl(subscriptionId, resourceGroupName, serviceName, sid), token,
      sid);
  }

  public async Task DeleteSubscription(string subscriptionId, string resourceGroupName, string serviceName,
    string sid)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);

    using var request = new HttpRequestMessage(HttpMethod.Delete,
      SubscriptionUrl(subscriptionId, resourceGroupName, serviceName, sid));
    request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

    using var response = await httpClient.SendAsync(request);
    // 404 means it is already gone, which is the state we want.
    if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound)
    {
      logger.LogInformation("Deleted APIM subscription {Sid} in {Service}", sid, serviceName);
      return;
    }

    var content = await response.Content.ReadAsStringAsync();
    throw new HttpRequestException(
      $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when deleting subscription '{sid}': {content}",
      inner: null, response.StatusCode);
  }

  private static string SubscriptionUrl(string subscriptionId, string resourceGroupName, string serviceName,
    string sid) =>
    $"/subscriptions/{subscriptionId}/resourceGroups/{resourceGroupName}/providers/Microsoft.ApiManagement/service/{serviceName}/subscriptions/{sid}?api-version=2024-05-01";

  private async Task<bool> SubscriptionExistsAsync(string urlSubscription, string token, string sid)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, urlSubscription);
    request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

    using var response = await httpClient.SendAsync(request);
    switch (response.StatusCode)
    {
      case HttpStatusCode.NotFound:
        return false;
      case HttpStatusCode.OK:
        return true;
      default:
        var content = await response.Content.ReadAsStringAsync();
        throw new HttpRequestException(
          $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when checking subscription '{sid}': {content}",
          inner: null, response.StatusCode);
    }
  }

  private async Task<string> GetTokenAsync(CancellationToken ct)
  {
    var token = await credential.GetTokenAsync(
      new TokenRequestContext(["https://management.azure.com/.default"]), ct);
    return token.Token;
  }
}
