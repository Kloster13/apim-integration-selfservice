using System.Collections.Concurrent;
using apim_service.Clients;
using Moq;

namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>
/// Mocks of the APIM worker's Azure clients that remember what was created, so a later delivery of the same message
/// sees the subscription an earlier one created, and a rollback removes it again. Tests verify calls on the mocks.
/// </summary>
public sealed class FakeApim
{
  public const string PrimaryKey = "primary-key-123";

  public Mock<IAzureManagementClient> Azure { get; } = new();
  public Mock<IKeyVaultClient> KeyVault { get; } = new();

  /// <summary>The APIM subscriptions that exist, by APIM service name and subscription name.</summary>
  public ConcurrentDictionary<(string Service, string Name), CreatedSubscription> Subscriptions { get; } = new();

  /// <summary>Thrown by GetPrimaryKey when it returns an exception. Called once per GetPrimaryKey call.</summary>
  public Func<Exception?> FailGetPrimaryKey { get; set; } = () => null;

  public FakeApim()
  {
    Azure.Setup(a => a.GetSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
      .Returns((string _, string _, string service, string name) =>
        Task.FromResult(Subscriptions.TryGetValue((service, name), out var existing) ? existing : null));

    Azure.Setup(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<string>(), It.IsAny<string>()))
      .Returns((string azureSubscriptionId, string resourceGroup, string service, string productId, string name) =>
      {
        var created = new CreatedSubscription(name, $"{name} display", "active", DateTimeOffset.UtcNow,
          $"/subscriptions/{azureSubscriptionId}/resourceGroups/{resourceGroup}/providers/Microsoft.ApiManagement" +
          $"/service/{service}/products/{productId}");
        Subscriptions[(service, name)] = created;
        return Task.FromResult(created);
      });

    Azure.Setup(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
      .Returns((string _, string _, string service, string name) =>
      {
        Subscriptions.TryRemove((service, name), out _);
        return Task.CompletedTask;
      });

    Azure.Setup(a => a.GetPrimaryKey(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
      .Returns(() => FailGetPrimaryKey() is { } failure
        ? Task.FromException<string>(failure)
        : Task.FromResult(PrimaryKey));

    KeyVault.Setup(k => k.SetSecretAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<IReadOnlyDictionary<string, string>>()))
      .Returns((string _, string secretName, string _, IReadOnlyDictionary<string, string> _) =>
        Task.FromResult(secretName));
  }

  /// <summary>Adds a subscription that someone else created before the order, on the product the order asks for.</summary>
  public void AddExisting(string service, string name, string productId, DateTimeOffset createdDate) =>
    Subscriptions[(service, name)] = new CreatedSubscription(name, "Someone else's", "active", createdDate,
      $"/products/{productId}");
}
