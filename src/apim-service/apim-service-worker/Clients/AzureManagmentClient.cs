using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;

namespace apim_service.Clients;

public class AzureManagementClient(
  HttpClient httpClient,
  ILogger<AzureManagementClient> logger,
  TokenCredential credential) : IAzureManagementClient
{
  public async Task CreateSubscription(string subscriptionId, string resourceGroupName,string serviceName, string productId, string sid)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);

    var urlSubscription =
      $"/subscriptions/{subscriptionId}/resourceGroups/{resourceGroupName}/providers/Microsoft.ApiManagement/service/{serviceName}/subscriptions/{sid}?api-version=2024-05-01";
    
    await EnsureSubscriptionDoesNotExistAsync(urlSubscription, token, sid, serviceName);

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

    logger.LogInformation("Created APIM subscription {Sid} in {Service}: {Response}", sid, serviceName, content);
  }

  private async Task EnsureSubscriptionDoesNotExistAsync(string urlSubscription, string token, string sid,
    string serviceName)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, urlSubscription);
    request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

    using var response = await httpClient.SendAsync(request);
    switch (response.StatusCode)
    {
      case HttpStatusCode.NotFound:
        return; // free to create
      case HttpStatusCode.OK:
        throw new InvalidOperationException($"APIM subscription '{sid}' already exists in '{serviceName}'.");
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
