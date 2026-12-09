using Entities;
using Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace DatabaseRepositories.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<IntegrationType> IntegrationTypes => Set<IntegrationType>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<AnswerOption> AnswerOptions => Set<AnswerOption>();
    public DbSet<Transition> Transitions => Set<Transition>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderAnswer> OrderAnswers => Set<OrderAnswer>();
    public DbSet<OrderStep> OrderSteps => Set<OrderStep>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var translator = new UpperSnakeCaseNameTranslator();
        modelBuilder.HasPostgresEnum<QuestionType>(nameTranslator: translator);
        modelBuilder.HasPostgresEnum<OrderStatus>(nameTranslator: translator);
        modelBuilder.HasPostgresEnum<StepStatus>(nameTranslator: translator);
        modelBuilder.HasPostgresEnum<TextFormat>(nameTranslator: translator);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // snake_case column names, as in the EER diagram
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
            property.SetColumnName(SnakeCase.Lower(property.Name));
    }
}
