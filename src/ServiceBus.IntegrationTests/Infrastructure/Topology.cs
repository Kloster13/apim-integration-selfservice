namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>The topic and subscriptions in servicebus-config.json, with the config keys the projects use for them.</summary>
public static class Topology
{
  public const string Topic = "sbt-selfservice";

  public const string Apim = "sbts-apim-service";
  public const string EntraId = "sbts-entra-id-service";
  public const string KeyVault = "sbts-key-vault-service";
  public const string Portal = "sbts-portal-service";
  public const string Notification = "sbts-notification-service";

  public static readonly string[] AllSubscriptions = [Apim, EntraId, KeyVault, Portal, Notification];

  /// <summary>
  /// The ServiceBus section of a host's configuration, as the projects' appsettings.json have it, with every
  /// subscription key a consumer reads (ServiceBus:Topics:sbt-selfservice:Subscriptions:{key}).
  /// </summary>
  public static Dictionary<string, string?> ServiceBusConfig() => new()
  {
    ["ServiceBus:ConnectionString"] = TestEnvironment.ServiceBusConnectionString,
    [$"ServiceBus:Topics:{Topic}:Name"] = Topic,
    [$"ServiceBus:Topics:{Topic}:Subscriptions:apim-service"] = Apim,
    [$"ServiceBus:Topics:{Topic}:Subscriptions:entra-id-service"] = EntraId,
    [$"ServiceBus:Topics:{Topic}:Subscriptions:key-vault-service"] = KeyVault,
    [$"ServiceBus:Topics:{Topic}:Subscriptions:portal-service"] = Portal,
    [$"ServiceBus:Topics:{Topic}:Subscriptions:notification-service"] = Notification
  };
}
