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
  /// <summary>Creates the subscription on the product. Throws if it already exists or Azure returns an error.</summary>
  /// <summary>Creates the subscription on the product. Throws if it already exists or Azure returns an error.</summary>
  public async Task<CreatedSubscription> CreateSubscription(string azureSubscriptionId, string resourceGroupName,
    string serviceName, string productId, string subscriptionName)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);

    var urlSubscription = SubscriptionUrl(azureSubscriptionId, resourceGroupName, serviceName, subscriptionName);

    if (await SubscriptionExistsAsync(urlSubscription, token, subscriptionName))
      throw new InvalidOperationException($"APIM subscription '{subscriptionName}' already exists in '{serviceName}'.");

    var body = new
    {
      properties = new
      {
        displayName = subscriptionName,
        scope =
          $"/subscriptions/{azureSubscriptionId}/resourceGroups/{resourceGroupName}/providers/Microsoft.ApiManagement/service/{serviceName}/products/{productId}",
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

    if (!response.IsSuccessStatusCode)
      throw new HttpRequestException(
        $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when creating subscription '{subscriptionName}': {content}",
        inner: null, response.StatusCode);

    var createdSubscription = ParseSubscription(content, subscriptionName);
    logger.LogInformation("Created APIM subscription {Name} in {Service}", createdSubscription.Name, serviceName);
    return createdSubscription;
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<CreatedSubscription?> GetSubscription(string azureSubscriptionId, string resourceGroupName,
    string serviceName, string subscriptionName)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);

    using var request = new HttpRequestMessage(HttpMethod.Get,
      SubscriptionUrl(azureSubscriptionId, resourceGroupName, serviceName, subscriptionName));
    request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

    using var response = await httpClient.SendAsync(request);
    if (response.StatusCode == HttpStatusCode.NotFound)
      return null;

    var content = await response.Content.ReadAsStringAsync();
    if (!response.IsSuccessStatusCode)
      throw new HttpRequestException(
        $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when reading subscription '{subscriptionName}': {content}",
        inner: null, response.StatusCode);

    return ParseSubscription(content, subscriptionName);
  }

  private static CreatedSubscription ParseSubscription(string content, string subscriptionName)
  {
    using var json = JsonDocument.Parse(content);
    var root = json.RootElement;
    var name = root.GetProperty("name").GetString() ?? subscriptionName;
    var properties = root.GetProperty("properties");
    var displayName = properties.GetProperty("displayName").GetString() ?? name;
    var state = properties.TryGetProperty("state", out var stateElement) ? stateElement.GetString() : null;
    var scope = properties.TryGetProperty("scope", out var scopeElement) ? scopeElement.GetString() : null;
    DateTimeOffset? createdDate = properties.TryGetProperty("createdDate", out var createdElement)
                                  && createdElement.TryGetDateTimeOffset(out var created)
      ? created
      : null;

    return new CreatedSubscription(name, displayName, state ?? "active", createdDate, scope ?? "");
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task DeleteSubscription(string azureSubscriptionId, string resourceGroupName, string serviceName,
    string subscriptionName)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);

    using var request = new HttpRequestMessage(HttpMethod.Delete,
      SubscriptionUrl(azureSubscriptionId, resourceGroupName, serviceName, subscriptionName));
    request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

    using var response = await httpClient.SendAsync(request);
    if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound)
    {
      logger.LogInformation("Deleted APIM subscription {SubscriptionName} in {Service}", subscriptionName, serviceName);
      return;
    }

    var content = await response.Content.ReadAsStringAsync();
    throw new HttpRequestException(
      $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when deleting subscription '{subscriptionName}': {content}",
      inner: null, response.StatusCode);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<string> GetPrimaryKey(string azureSubscriptionId, string resourceGroupName, string serviceName,
    string subscriptionName)
  {
    var token = await GetTokenAsync(ct: CancellationToken.None);

    // The keys come from listSecrets.
    using var request = new HttpRequestMessage(HttpMethod.Post,
      $"{SubscriptionPath(azureSubscriptionId, resourceGroupName, serviceName, subscriptionName)}/listSecrets{ApiVersionQuery}");
    request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");

    using var response = await httpClient.SendAsync(request);
    var content = await response.Content.ReadAsStringAsync();

    // The success body holds the keys and is not logged.
    if (!response.IsSuccessStatusCode)
      throw new HttpRequestException(
        $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when reading keys for subscription '{subscriptionName}': {content}",
        inner: null, response.StatusCode);

    using var json = JsonDocument.Parse(content);
    var primaryKey = json.RootElement.GetProperty("primaryKey").GetString();
    if (string.IsNullOrWhiteSpace(primaryKey))
      throw new InvalidOperationException($"APIM returned no primary key for subscription '{subscriptionName}'.");

    return primaryKey;
  }

  private const string ApiVersionQuery = "?api-version=2024-05-01";

  private static string SubscriptionPath(string azureSubscriptionId, string resourceGroupName, string serviceName,
    string subscriptionName) =>
    $"/subscriptions/{azureSubscriptionId}/resourceGroups/{resourceGroupName}/providers/Microsoft.ApiManagement/service/{serviceName}/subscriptions/{subscriptionName}";

  private static string SubscriptionUrl(string azureSubscriptionId, string resourceGroupName, string serviceName,
    string subscriptionName) =>
    SubscriptionPath(azureSubscriptionId, resourceGroupName, serviceName, subscriptionName) + ApiVersionQuery;

  private async Task<bool> SubscriptionExistsAsync(string urlSubscription, string token, string subscriptionName)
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
          $"APIM returned {(int)response.StatusCode} {response.ReasonPhrase} when checking subscription '{subscriptionName}': {content}",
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
