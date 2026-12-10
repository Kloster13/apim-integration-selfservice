using DatabaseRepositories.Data;
using Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace PortalBackend.Tests.IntegrationTests.Infrastructure;

/// <summary>
/// The real <see cref="AppDbContext"/> model, with the test run's suffix on every table and enum type. The repositories
/// take an <see cref="AppDbContext"/>, so they work on the test tables without knowing it.
/// </summary>
public sealed class TestAppDbContext(DbContextOptions<AppDbContext> options, string suffix) : AppDbContext(options)
{
  public string Suffix { get; } = suffix;

  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    base.OnModelCreating(modelBuilder);

    foreach (var entityType in modelBuilder.Model.GetEntityTypes())
      entityType.SetTableName($"{entityType.GetTableName()}_{Suffix}");
  }

  public static DbContextOptions<AppDbContext> CreateOptions(string connectionString, string suffix)
  {
    var translator = new UpperSnakeCaseLabels();
    return new DbContextOptionsBuilder<AppDbContext>()
      .UseNpgsql(connectionString, npgsql =>
      {
        npgsql.MapEnum<QuestionType>($"question_type_{suffix}", nameTranslator: translator);
        npgsql.MapEnum<OrderStatus>($"order_status_{suffix}", nameTranslator: translator);
        npgsql.MapEnum<StepStatus>($"step_status_{suffix}", nameTranslator: translator);
        npgsql.MapEnum<TextFormat>($"text_format_{suffix}", nameTranslator: translator);
      })
      .ReplaceService<IModelCacheKeyFactory, SuffixModelCacheKeyFactory>()
      .Options;
  }

  /// <summary>EF caches the model per context type. The suffix is part of the model, so it is part of the key.</summary>
  private sealed class SuffixModelCacheKeyFactory : IModelCacheKeyFactory
  {
    public object Create(DbContext context, bool designTime) =>
      (context.GetType(), (context as TestAppDbContext)?.Suffix, designTime);
  }

  /// <summary>
  /// Enum labels as in production, e.g. InProgress -> IN_PROGRESS. The production translator is internal, so this is a
  /// copy of it.
  /// </summary>
  private sealed class UpperSnakeCaseLabels : INpgsqlNameTranslator
  {
    public string TranslateTypeName(string clrName) => Lower(clrName);
    public string TranslateMemberName(string clrName) => Lower(clrName).ToUpperInvariant();

    private static string Lower(string name) =>
      string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? $"_{char.ToLowerInvariant(c)}" : $"{char.ToLowerInvariant(c)}"));
  }
}
