using CoolingSystem.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CoolingSystem.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICoolingUnitService, CoolingUnitService>();
        return services;
    }
}
