using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StorageAlerts.Application.Locations;

namespace StorageAlerts.Application;

/// <summary>Registers everything the Application layer provides. Called from Program.cs.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Scoped = one instance per HTTP request.
        services.AddScoped<ILocationService, LocationService>();

        // Validators are stateless, so one shared instance is enough.
        services.AddSingleton<IValidator<CreateLocationRequest>, CreateLocationRequestValidator>();
        services.AddSingleton<IValidator<UpdateLocationRequest>, UpdateLocationRequestValidator>();

        return services;
    }
}
