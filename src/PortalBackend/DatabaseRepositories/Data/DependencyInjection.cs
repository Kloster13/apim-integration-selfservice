using DatabaseRepositories.RepositoryImplementations;
using Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection; 
using Contracts.RepositoryContracts;

namespace DatabaseRepositories.Data;
public static class DependencyInjection
{
    /// <summary>Registers the Npgsql <see cref="AppDbContext"/>, the repositories and the unit of work.</summary>
    /// <summary>Registers the Npgsql <see cref="AppDbContext"/>, the repositories and the unit of work.</summary>
    public static IServiceCollection AddDatabase(this IServiceCollection services, string connectionString)
    {
        var translator = new UpperSnakeCaseNameTranslator();
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.MapEnum<QuestionType>(nameTranslator: translator);
            npgsql.MapEnum<OrderStatus>(nameTranslator: translator);
            npgsql.MapEnum<StepStatus>(nameTranslator: translator);
            npgsql.MapEnum<TextFormat>(nameTranslator: translator);
        }));
        services.AddScoped<IIntegrationTypeRepository, IntegrationTypeRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IQuestionRepository, QuestionRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
