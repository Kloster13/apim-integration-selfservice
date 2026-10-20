using Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RepositoryContracts;

namespace DatabaseRepositories;

public static class DependencyInjection
{
    public static IServiceCollection AddDatabase(this IServiceCollection services, string connectionString)
    {
        var translator = new UpperSnakeCaseNameTranslator();
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.MapEnum<QuestionType>(nameTranslator: translator);
            npgsql.MapEnum<OrderStatus>(nameTranslator: translator);
            npgsql.MapEnum<StepStatus>(nameTranslator: translator);
        }));
        services.AddScoped<IIntegrationTypeRepository, IntegrationTypeRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
