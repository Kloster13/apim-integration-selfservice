using Azure.Messaging.ServiceBus;
using Npgsql;
using PortalBackend.Tests.IntegrationTests.Infrastructure;

namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>
/// Where the emulator and Postgres are, and whether they are running. Each check runs once per test run, when the first
/// test is discovered, and the answer is used to skip the tests that need them.
/// </summary>
public static class TestEnvironment
{
  /// <summary>Overrides the emulator connection string.</summary>
  public const string ConnectionStringVariable = "SERVICEBUS_TEST_CONNECTION";

  /// <summary>The emulator connection string from every project's appsettings.json.</summary>
  public const string DefaultConnectionString =
    "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";

  public static string ServiceBusConnectionString { get; } =
    Environment.GetEnvironmentVariable(ConnectionStringVariable) is { Length: > 0 } fromEnvironment
      ? fromEnvironment
      : DefaultConnectionString;

  /// <summary>The Postgres connection string DatabaseFixture uses (PORTAL_TEST_DB or the local dev database).</summary>
  public static string PostgresConnectionString => new DatabaseFixture().ConnectionString;

  private static readonly Lazy<string?> ServiceBusProblem = new(() => Task.Run(ProbeServiceBusAsync).GetAwaiter().GetResult());
  private static readonly Lazy<string?> PostgresProblem = new(() => Task.Run(ProbePostgresAsync).GetAwaiter().GetResult());

  /// <summary>Null when the emulator answers, otherwise why the tests are skipped.</summary>
  public static string? ServiceBusUnavailableReason => ServiceBusProblem.Value;

  /// <summary>Null when Postgres answers, otherwise why the tests are skipped.</summary>
  public static string? PostgresUnavailableReason => PostgresProblem.Value;

  // Peeks one subscription from servicebus-config.json. That proves the emulator is up and has loaded its entities,
  // which an open port alone does not: the emulator listens some time before it is ready.
  private static async Task<string?> ProbeServiceBusAsync()
  {
    try
    {
      await using var client = new ServiceBusClient(ServiceBusConnectionString, new ServiceBusClientOptions
      {
        RetryOptions = new ServiceBusRetryOptions { MaxRetries = 0, TryTimeout = TimeSpan.FromSeconds(5) }
      });
      await using var receiver = client.CreateReceiver(Topology.Topic, Topology.Portal);
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
      await receiver.PeekMessageAsync(cancellationToken: timeout.Token);
      return null;
    }
    catch (Exception e)
    {
      return "The Service Bus emulator is not running or not ready. Start it with 'docker compose up -d' in the " +
             $"repository root, or set {ConnectionStringVariable}. ({e.GetType().Name}: {e.Message})";
    }
  }

  private static async Task<string?> ProbePostgresAsync()
  {
    try
    {
      var builder = new NpgsqlConnectionStringBuilder(PostgresConnectionString) { Timeout = 3 };
      await using var connection = new NpgsqlConnection(builder.ConnectionString);
      await connection.OpenAsync();
      return null;
    }
    catch (Exception e)
    {
      return $"Postgres is not running. Start it, or set {DatabaseFixture.ConnectionStringVariable}. " +
             $"({e.GetType().Name}: {e.Message})";
    }
  }

  /// <summary>The repository root: the folder with apim-integration-selfservice.sln.</summary>
  public static string RepositoryRoot { get; } = FindRepositoryRoot();

  private static string FindRepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
      if (File.Exists(Path.Combine(dir.FullName, "apim-integration-selfservice.sln")))
        return dir.FullName;
    }

    throw new InvalidOperationException(
      $"Could not find apim-integration-selfservice.sln above {AppContext.BaseDirectory}.");
  }
}
