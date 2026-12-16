using System.Reflection;
using System.Text.Json;
using apim_service;
using key_vault_service_worker;
using Messaging;
using Microsoft.Extensions.Configuration;
using ServiceBus.IntegrationTests.Infrastructure;

namespace ServiceBus.IntegrationTests;

/// <summary>
/// The workers' settings against servicebus-config.json, read from the files. No emulator needed. User secrets and
/// environment variables are not visible here, so a MaxDeliveryCount set there is not checked.
/// </summary>
[Trait("Category", "ServiceBusIntegration")]
public class ConfigurationConsistencyTests
{
  private record SubscriptionConfig(string Name, int MaxDeliveryCount, string LockDuration, List<string> EventTypes);

  private static readonly Lazy<Dictionary<string, SubscriptionConfig>> Subscriptions = new(ReadEmulatorConfig);

  /// <summary>Each project with a Service Bus consumer, and the subscription key its consumer reads.</summary>
  public static TheoryData<string, string> Consumers => new()
  {
    { "src/apim-service/apim-service-worker", "apim-service" },
    { "src/key-vault-service/key-vault-service-worker", "key-vault-service" },
    { "src/entra-id-service/entra-id-worker", "entra-id-service" },
    { "src/notification-service/notification-service-worker", "notification-service" },
    { "src/PortalBackend/PortalWebApi", "portal-service" }
  };

  [Fact]
  public void ApimWorker_MaxDeliveryCount_MatchesItsSubscription()
  {
    var config = ReadAppSettings("src/apim-service/apim-service-worker");
    var options = config.GetSection(ApimOptions.SectionName).Get<ApimOptions>() ?? new ApimOptions();

    Assert.Equal(Subscription(config, "apim-service").MaxDeliveryCount, options.MaxDeliveryCount);
  }

  [Fact]
  public void KeyVaultWorker_MaxDeliveryCount_MatchesItsSubscription()
  {
    var config = ReadAppSettings("src/key-vault-service/key-vault-service-worker");
    var options = config.GetSection(KeyVaultOptions.SectionName).Get<KeyVaultOptions>() ?? new KeyVaultOptions();

    Assert.Equal(Subscription(config, "key-vault-service").MaxDeliveryCount, options.MaxDeliveryCount);
  }

  [Theory]
  [MemberData(nameof(Consumers))]
  public void Consumer_SubscriptionAndTopic_ExistInTheEmulatorConfig(string project, string subscriptionKey)
  {
    var config = ReadAppSettings(project);

    Assert.Equal(Topology.Topic, config[$"ServiceBus:Topics:{Topology.Topic}:Name"]);
    Assert.NotNull(Subscription(config, subscriptionKey));
  }

  public static TheoryData<string> Projects => new(Consumers.Select(row => (string)row[0]));

  [Theory]
  [MemberData(nameof(Projects))]
  public void Project_EverySubscriptionItNames_ExistsInTheEmulatorConfig(string project)
  {
    var names = ReadAppSettings(project).GetSection($"ServiceBus:Topics:{Topology.Topic}:Subscriptions")
      .GetChildren().Select(c => c.Value).ToList();

    Assert.NotEmpty(names);
    Assert.All(names, name => Assert.Contains(name!, Subscriptions.Value.Keys));
  }

  [Fact]
  public void EveryEventType_IsFilteredToExactlyOneSubscription()
  {
    var eventTypes = typeof(ServiceBusPublisher.EventTypes)
      .GetFields(BindingFlags.Public | BindingFlags.Static)
      .Where(f => f.IsLiteral)
      .Select(f => (string)f.GetRawConstantValue()!)
      .ToList();

    Assert.Equal(7, eventTypes.Count);
    Assert.All(eventTypes, eventType =>
      Assert.Single(Subscriptions.Value.Values, s => s.EventTypes.Contains(eventType)));

    // Nothing is filtered on that the publisher never sends.
    Assert.All(Subscriptions.Value.Values.SelectMany(s => s.EventTypes), t => Assert.Contains(t, eventTypes));
  }

  [Fact]
  public void EverySubscription_HasTheSettingsTheWorkersAssume()
  {
    Assert.Equal(Topology.AllSubscriptions.Order(), Subscriptions.Value.Keys.Order());
    Assert.All(Subscriptions.Value.Values, s =>
    {
      Assert.Equal(new ApimOptions().MaxDeliveryCount, s.MaxDeliveryCount);
      Assert.Equal("PT2M", s.LockDuration);
    });
  }

  private static SubscriptionConfig Subscription(IConfiguration config, string key)
  {
    var name = config[$"ServiceBus:Topics:{Topology.Topic}:Subscriptions:{key}"];
    Assert.False(string.IsNullOrEmpty(name), $"ServiceBus:Topics:{Topology.Topic}:Subscriptions:{key} is not set.");
    Assert.True(Subscriptions.Value.TryGetValue(name!, out var subscription),
      $"Subscription '{name}' is not in servicebus-config.json.");
    return subscription;
  }

  // appsettings.json and appsettings.Development.json, as the host reads them in development.
  private static IConfiguration ReadAppSettings(string project)
  {
    var folder = Path.Combine(TestEnvironment.RepositoryRoot, project);
    return new ConfigurationBuilder()
      .AddJsonFile(Path.Combine(folder, "appsettings.json"), optional: false)
      .AddJsonFile(Path.Combine(folder, "appsettings.Development.json"), optional: true)
      .Build();
  }

  private static Dictionary<string, SubscriptionConfig> ReadEmulatorConfig()
  {
    using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestEnvironment.RepositoryRoot,
      "servicebus-config.json")));

    var topic = json.RootElement.GetProperty("UserConfig").GetProperty("Namespaces")[0].GetProperty("Topics")
      .EnumerateArray().Single(t => t.GetProperty("Name").GetString() == Topology.Topic);
    Assert.False(topic.GetProperty("Properties").GetProperty("RequiresDuplicateDetection").GetBoolean());

    return topic.GetProperty("Subscriptions").EnumerateArray().Select(s =>
    {
      var properties = s.GetProperty("Properties");
      var eventTypes = s.GetProperty("Rules").EnumerateArray().Select(rule =>
      {
        var ruleProperties = rule.GetProperty("Properties");
        Assert.Equal("Correlation", ruleProperties.GetProperty("FilterType").GetString());
        var filter = ruleProperties.GetProperty("CorrelationFilter").GetProperty("Properties");
        var single = Assert.Single(filter.EnumerateObject()); // EventType is the only property filtered on
        Assert.Equal(ServiceBusPublisher.MessageProperties.EventType, single.Name);
        return single.Value.GetString()!;
      }).ToList();

      return new SubscriptionConfig(s.GetProperty("Name").GetString()!, properties.GetProperty("MaxDeliveryCount").GetInt32(),
        properties.GetProperty("LockDuration").GetString()!, eventTypes);
    }).ToDictionary(s => s.Name);
  }
}
