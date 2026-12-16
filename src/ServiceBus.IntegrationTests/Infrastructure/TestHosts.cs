using apim_service;
using Azure.Messaging.ServiceBus;
using DatabaseRepositories.Data;
using entra_id_worker;
using key_vault_service_worker;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
using Messaging.ServiceBusUtils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using notification_service_worker;
using PortalBackend.Tests.IntegrationTests.Infrastructure;
using PortalWebApi.BackgroundServices;
using Services;
using ApimAzureClient = apim_service.Clients.IAzureManagementClient;
using ApimKeyVaultClient = apim_service.Clients.IKeyVaultClient;
using KeyVaultClient = key_vault_service_worker.Clients.IKeyVaultClient;

namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>A host under test. Disposing it stops the consumers first, so every message they hold is settled.</summary>
public sealed class TestHost(IHost host) : IAsyncDisposable
{
  private bool stopped;

  public IServiceProvider Services => host.Services;

  public async Task StartAsync()
  {
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    await host.StartAsync(timeout.Token);
  }

  /// <summary>
  /// Stops the consumers. StopProcessingAsync waits for the message in hand, so after this every message the host
  /// received has been completed, abandoned or dead-lettered.
  /// </summary>
  public async Task StopAsync()
  {
    if (stopped)
      return;
    stopped = true;
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    await host.StopAsync(timeout.Token);
  }

  public async ValueTask DisposeAsync()
  {
    await StopAsync();
    // ServiceBusClient is only IAsyncDisposable, so the container must be disposed asynchronously.
    if (host is IAsyncDisposable asyncDisposable)
      await asyncDisposable.DisposeAsync();
    else
      host.Dispose();
  }
}

/// <summary>
/// The worker and portal hosts, in process. Each registers what its Program.cs registers, on in-memory configuration
/// shaped like its appsettings.json. Only the Azure clients are replaced (by mocks), and the portal's database context
/// points at the test tables. Keep these in step with the Program.cs files.
/// </summary>
public static class TestHosts
{
  public const string IntegrationName = "3PL";

  /// <summary>The environments the APIM and Key Vault hosts are configured for.</summary>
  public static readonly ApimEnvironmentName[] Environments = [ApimEnvironmentName.SB, ApimEnvironmentName.QA];

  public static string ProductId(ApimEnvironmentName env) => $"product-{Key(env)}";
  public static string VaultUri(ApimEnvironmentName env) => $"https://kv-{Key(env)}.vault.azure.net/";
  public static string SystemId(ApimEnvironmentName env) => $"SYS-{env}";
  private static string Key(ApimEnvironmentName env) => env.ToString().ToLowerInvariant();

  /// <summary>As apim-service-worker/Program.cs, with the Azure clients replaced.</summary>
  public static HostApplicationBuilder Apim(LogCapture logs, ApimAzureClient azure, ApimKeyVaultClient keyVault)
  {
    var config = Topology.ServiceBusConfig();
    foreach (var env in Environments)
    {
      var prefix = $"{ApimOptions.SectionName}:Environments:{env}";
      config[$"{prefix}:AzureSubscriptionId"] = $"sub-{Key(env)}";
      config[$"{prefix}:ServiceName"] = $"apim-{Key(env)}";
      config[$"{prefix}:ResourceGroupName"] = $"rg-{Key(env)}";
      config[$"{prefix}:VaultURI"] = VaultUri(env);
      config[$"{prefix}:Products:{IntegrationName}"] = ProductId(env);
    }
    // Apim:MaxDeliveryCount is not set, as in appsettings.json, so the default in ApimOptions is used.

    var builder = NewBuilder(logs, config);
    builder.Services.AddSingleton(_ => new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));
    builder.Services.AddSingleton<IOrderMessagePublisher, ServiceBusPublisher>();
    builder.Services.AddScoped<SubscriptionHandler>();
    builder.Services.AddHostedService<ApimMessageConsumer>();
    builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));
    builder.Services.Configure<ApimOptions>(builder.Configuration.GetSection(ApimOptions.SectionName));

    // Instead of TokenCredential, AzureManagementClient and KeyVaultClient.
    builder.Services.AddSingleton(azure);
    builder.Services.AddSingleton(keyVault);
    return builder;
  }

  /// <summary>As key-vault-service-worker/Program.cs, with the Azure client replaced.</summary>
  public static HostApplicationBuilder KeyVault(LogCapture logs, KeyVaultClient keyVault)
  {
    var config = Topology.ServiceBusConfig();
    foreach (var env in Environments)
    {
      var prefix = $"{KeyVaultOptions.SectionName}:Environments:{env}";
      config[$"{prefix}:VaultURI"] = VaultUri(env);
      config[$"{prefix}:SystemID"] = SystemId(env);
    }
    // KeyVault:MaxDeliveryCount is not set, as in appsettings.json, so the default in KeyVaultOptions is used.

    var builder = NewBuilder(logs, config);
    builder.Services.AddSingleton(_ => new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));
    builder.Services.AddSingleton<IOrderMessagePublisher, ServiceBusPublisher>();
    builder.Services.AddScoped<KeyVaultHandler>();
    builder.Services.AddHostedService<KeyVaultMessageConsumer>();
    builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));
    builder.Services.Configure<KeyVaultOptions>(builder.Configuration.GetSection(KeyVaultOptions.SectionName));

    // Instead of TokenCredential and KeyVaultClient.
    builder.Services.AddSingleton(keyVault);
    return builder;
  }

  /// <summary>As entra-id-worker/Program.cs. The worker is simulated and talks to no Azure service.</summary>
  public static HostApplicationBuilder EntraId(LogCapture logs)
  {
    var builder = NewBuilder(logs, Topology.ServiceBusConfig());
    builder.Services.AddSingleton(_ => new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));
    builder.Services.AddSingleton<IOrderMessagePublisher, ServiceBusPublisher>();
    builder.Services.AddScoped<EntraIdHandler>();
    builder.Services.AddHostedService<EntraIdMessageConsumer>();
    builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));
    return builder;
  }

  /// <summary>As notification-service-worker/Program.cs.</summary>
  public static HostApplicationBuilder Notification(LogCapture logs)
  {
    var builder = NewBuilder(logs, Topology.ServiceBusConfig());
    builder.Services.AddSingleton(_ => new ServiceBusClient(builder.Configuration["ServiceBus:ConnectionString"]));
    builder.Services.AddScoped<OrderCompletedHandler>();
    builder.Services.AddScoped<OrderFailedHandler>();
    builder.Services.AddHostedService<OrderEndedConsumer>();
    builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));
    return builder;
  }

  /// <summary>
  /// The Service Bus part of PortalWebApi/Program.cs: the database, the services, <see cref="OrderUpdatedHandler"/> and
  /// <see cref="OrderUpdatedConsumer"/>. StepTimeoutWatchdog and OrderDispatchRetryService are left out, so nothing but
  /// the consumer changes orders. Controllers, OpenAPI and the HTTP pipeline are not needed.
  /// </summary>
  public static HostApplicationBuilder Portal(LogCapture logs, DatabaseFixture db)
  {
    var builder = NewBuilder(logs, Topology.ServiceBusConfig());
    builder.Services.AddDatabase(db.ConnectionString);
    builder.Services.AddScoped<AppDbContext>(_ => db.CreateContext()); // registered last, so it wins
    builder.Services.AddSingleton(sp =>
    {
      var config = sp.GetRequiredService<IConfiguration>();
      return new ServiceBusClient(config["ServiceBus:ConnectionString"]);
    });
    builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection("ServiceBus"));
    builder.Services.AddSingleton<IOrderMessagePublisher, ServiceBusPublisher>();
    builder.Services.AddScoped<FlowService>();
    builder.Services.AddScoped<OrderService>();
    builder.Services.AddScoped<IntegrationService>();
    builder.Services.AddScoped<OrderUpdatedHandler>();
    builder.Services.AddHostedService<OrderUpdatedConsumer>();
    return builder;
  }

  // No appsettings.json, user secrets or environment variables: the test output folder holds a copy of one of the
  // referenced projects' appsettings.json, and which one is not defined.
  private static HostApplicationBuilder NewBuilder(LogCapture logs, Dictionary<string, string?> config)
  {
    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
    {
      DisableDefaults = true,
      EnvironmentName = "IntegrationTest"
    });
    builder.Configuration.AddInMemoryCollection(config);
    builder.Logging.ClearProviders();
    builder.Logging.SetMinimumLevel(LogLevel.Information);
    builder.Logging.AddProvider(logs);
    return builder;
  }
}
