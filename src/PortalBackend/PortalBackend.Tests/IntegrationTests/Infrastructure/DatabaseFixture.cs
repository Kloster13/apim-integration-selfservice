using System.Globalization;
using DatabaseRepositories.Data;
using Messaging.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using PortalWebApi.BackgroundServices;
using Services;

namespace PortalBackend.Tests.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
  public const string Name = "Database";
}

/// <summary>
/// Creates the portal's tables by hand in the local Postgres, with a new UUID in every table and type name, and drops
/// them again when the test run ends. The real tables are never touched.
/// </summary>
/// <remarks>
/// The database comes from the environment variable PORTAL_TEST_DB, or else the local dev database from
/// appsettings.Development.json.
/// </remarks>
public sealed class DatabaseFixture : IAsyncLifetime
{
  public const string ConnectionStringVariable = "PORTAL_TEST_DB";
  private const string DefaultConnectionString =
    "Host=localhost;Port=5432;Database=apim_selfservice;Username=postgres;Password=1234";

  /// <summary>Written as a comment on every test table and type, so leftovers from a crashed run can be found.</summary>
  private const string Marker = "portal-backend-integration-test";

  /// <summary>Leftovers younger than this may belong to a run that is still going, so they are left alone.</summary>
  private static readonly TimeSpan LeftoverAge = TimeSpan.FromHours(1);

  private static readonly string[] Tables =
    ["integration_type", "question", "answer_option", "transition", "orders", "order_answer", "order_step"];

  private static readonly string[] Types = ["question_type", "order_status", "step_status", "text_format"];

  private DbContextOptions<AppDbContext>? options;

  public string ConnectionString { get; } =
    Environment.GetEnvironmentVariable(ConnectionStringVariable) is { Length: > 0 } fromEnvironment
      ? fromEnvironment
      : DefaultConnectionString;

  /// <summary>Added to every table and type name of this run, e.g. orders_3f2a9c….</summary>
  public string Suffix { get; } = Guid.NewGuid().ToString("N");

  public string Table(string name) => $"{name}_{Suffix}";

  public async Task InitializeAsync()
  {
    await using var connection = await OpenAsync();
    await DropLeftoversAsync(connection);

    await using var transaction = await connection.BeginTransactionAsync();
    await ExecuteAsync(connection, CreateSchemaSql(), transaction);
    await transaction.CommitAsync();

    options = TestAppDbContext.CreateOptions(ConnectionString, Suffix);
  }

  public async Task DisposeAsync()
  {
    await using var connection = await OpenAsync();
    await ExecuteAsync(connection, DropSql(Tables.Select(Table), Types.Select(Table)));
  }

  /// <summary>Empties every test table, so a test does not see the data of the one before.</summary>
  public async Task ResetAsync()
  {
    await using var connection = await OpenAsync();
    await ExecuteAsync(connection, $"TRUNCATE {string.Join(", ", Tables.Select(Table))} CASCADE;");
  }

  /// <summary>Loads the real seed data (REST API and 3PL flows) into the test tables.</summary>
  public async Task SeedAsync()
  {
    await using var context = CreateContext();
    await DatabaseSeeder.SeedAsync(context);
  }

  public TestAppDbContext CreateContext() =>
    new(options ?? throw new InvalidOperationException("The fixture is not initialized."), Suffix);

  /// <summary>
  /// The portal's real registrations from <see cref="DependencyInjection.AddDatabase"/>, with the context swapped for
  /// one on the test tables. Each scope is its own unit of work, as one request or one message is in the portal.
  /// </summary>
  public ServiceProvider CreateServices(IOrderMessagePublisher publisher)
  {
    var services = new ServiceCollection();
    services.AddDatabase(ConnectionString);
    services.AddScoped<AppDbContext>(_ => CreateContext()); // registered last, so it wins
    services.AddSingleton(publisher);
    services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
    services.AddScoped<FlowService>();
    services.AddScoped<OrderService>();
    services.AddScoped<IntegrationService>();
    services.AddScoped<OrderUpdatedHandler>();
    return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
  }

  /// <summary>Runs SQL against the test tables. Use <see cref="Table"/> for the table names.</summary>
  public async Task ExecuteAsync(string sql, params NpgsqlParameter[] parameters)
  {
    await using var connection = await OpenAsync();
    await ExecuteAsync(connection, sql, parameters: parameters);
  }

  public async Task<long> CountAsync(string table, string where = "true")
  {
    await using var connection = await OpenAsync();
    await using var command = new NpgsqlCommand($"SELECT count(*) FROM {Table(table)} WHERE {where}", connection);
    return (long)(await command.ExecuteScalarAsync())!;
  }

  private async Task<NpgsqlConnection> OpenAsync()
  {
    var connection = new NpgsqlConnection(ConnectionString);
    try
    {
      await connection.OpenAsync();
    }
    catch (Exception e)
    {
      await connection.DisposeAsync();
      throw new InvalidOperationException(
        $"The integration tests need Postgres. Start it, or set {ConnectionStringVariable} to a database the tests may " +
        "create and drop tables in.", e);
    }

    return connection;
  }

  private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, NpgsqlTransaction? transaction = null,
    params NpgsqlParameter[] parameters)
  {
    await using var command = new NpgsqlCommand(sql, connection, transaction);
    command.Parameters.AddRange(parameters);
    await command.ExecuteNonQueryAsync();
  }

  /// <summary>Drops test tables and types that a crashed run left behind. Only objects with the marker are touched.</summary>
  private static async Task DropLeftoversAsync(NpgsqlConnection connection)
  {
    const string sql = """
      SELECT c.relname, obj_description(c.oid, 'pg_class'), 'table'
      FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
      WHERE c.relkind = 'r' AND n.nspname = current_schema()
        AND obj_description(c.oid, 'pg_class') LIKE @marker
      UNION ALL
      SELECT t.typname, obj_description(t.oid, 'pg_type'), 'type'
      FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace
      WHERE n.nspname = current_schema() AND obj_description(t.oid, 'pg_type') LIKE @marker
      """;

    var tables = new List<string>();
    var types = new List<string>();
    await using (var command = new NpgsqlCommand(sql, connection))
    {
      command.Parameters.AddWithValue("marker", Marker + " %");
      await using var reader = await command.ExecuteReaderAsync();
      while (await reader.ReadAsync())
      {
        var createdText = reader.GetString(1)[(Marker.Length + 1)..];
        if (!DateTimeOffset.TryParse(createdText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
              out var created) || DateTimeOffset.UtcNow - created < LeftoverAge)
          continue;
        (reader.GetString(2) == "table" ? tables : types).Add(reader.GetString(0));
      }
    }

    if (tables.Count > 0 || types.Count > 0)
      await ExecuteAsync(connection, DropSql(tables, types));
  }

  private static string DropSql(IEnumerable<string> tables, IEnumerable<string> types)
  {
    var tableList = string.Join(", ", tables);
    var typeList = string.Join(", ", types);
    return (tableList.Length > 0 ? $"DROP TABLE IF EXISTS {tableList} CASCADE;\n" : "")
           + (typeList.Length > 0 ? $"DROP TYPE IF EXISTS {typeList} CASCADE;" : "");
  }

  /// <summary>
  /// The schema of the migrations (see AppDbContextModelSnapshot), written out by hand with the suffix on every name.
  /// Keep it in step with the entity configurations when they change.
  /// </summary>
  private string CreateSchemaSql()
  {
    var s = Suffix;
    var comment = $"{Marker} {DateTimeOffset.UtcNow:O}";

    return $"""
      CREATE TYPE question_type_{s} AS ENUM ('TEXT_INPUT', 'SINGLE_CHOICE', 'MULTIPLE_CHOICE');
      CREATE TYPE order_status_{s} AS ENUM ('RECEIVED', 'IN_PROGRESS', 'COMPLETED', 'FAILED');
      CREATE TYPE step_status_{s} AS ENUM ('RECEIVED', 'IN_PROGRESS', 'COMPLETED', 'FAILED');
      CREATE TYPE text_format_{s} AS ENUM ('NONE', 'URL');

      CREATE TABLE integration_type_{s} (
        id uuid PRIMARY KEY,
        name varchar(100) NOT NULL,
        description text NOT NULL
      );

      CREATE TABLE question_{s} (
        id uuid PRIMARY KEY,
        integration_type_id uuid NOT NULL REFERENCES integration_type_{s} (id) ON DELETE CASCADE,
        question_order integer NOT NULL,
        text text NOT NULL,
        question_type question_type_{s} NOT NULL,
        is_required boolean NOT NULL,
        text_format text_format_{s} NOT NULL DEFAULT 'NONE',
        is_start boolean NOT NULL
      );
      -- One start question per integration type
      CREATE UNIQUE INDEX ux_question_start_{s} ON question_{s} (integration_type_id) WHERE is_start;

      CREATE TABLE answer_option_{s} (
        id uuid PRIMARY KEY,
        question_id uuid NOT NULL REFERENCES question_{s} (id) ON DELETE CASCADE,
        label varchar(200) NOT NULL,
        value varchar(200) NOT NULL
      );

      CREATE TABLE transition_{s} (
        id uuid PRIMARY KEY,
        from_question_id uuid NOT NULL REFERENCES question_{s} (id) ON DELETE CASCADE,
        when_option_id uuid NULL REFERENCES answer_option_{s} (id) ON DELETE RESTRICT,
        to_question_id uuid NULL REFERENCES question_{s} (id) ON DELETE RESTRICT
      );
      -- One transition per (question, option); a NULL option is the single default transition
      CREATE UNIQUE INDEX ux_transition_from_when_{s} ON transition_{s} (from_question_id, when_option_id)
        NULLS NOT DISTINCT;

      CREATE TABLE orders_{s} (
        id uuid PRIMARY KEY,
        integration_type_id uuid NOT NULL REFERENCES integration_type_{s} (id) ON DELETE RESTRICT,
        requested_by varchar(200) NOT NULL,
        partner_name varchar(200) NOT NULL,
        created_at timestamp with time zone NOT NULL,
        status order_status_{s} NOT NULL
      );

      CREATE TABLE order_answer_{s} (
        id uuid PRIMARY KEY,
        order_id uuid NOT NULL REFERENCES orders_{s} (id) ON DELETE CASCADE,
        question_id uuid NOT NULL,
        question_text text NOT NULL,
        value text NOT NULL,
        environment varchar(10) NULL
      );

      CREATE TABLE order_step_{s} (
        id uuid PRIMARY KEY,
        order_id uuid NOT NULL REFERENCES orders_{s} (id) ON DELETE CASCADE,
        service_name varchar(100) NOT NULL,
        step_order integer NOT NULL,
        status step_status_{s} NOT NULL,
        result jsonb NULL,
        error_code varchar(100) NULL,
        user_message text NULL,
        updated_at timestamp with time zone NOT NULL
      );

      {string.Concat(Tables.Select(t => $"COMMENT ON TABLE {t}_{s} IS '{comment}';\n"))}
      {string.Concat(Types.Select(t => $"COMMENT ON TYPE {t}_{s} IS '{comment}';\n"))}
      """;
  }
}
