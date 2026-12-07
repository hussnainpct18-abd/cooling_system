using CoolingSystem.Application.Abstractions;
using CoolingSystem.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoolingSystem.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Singleton because the in-memory store must outlive a request.
        // When moving to EF Core, register the DbContext here and make the repository scoped.
        services.AddSingleton<ICoolingUnitRepository, InMemoryCoolingUnitRepository>();
        return services;
    }
}
