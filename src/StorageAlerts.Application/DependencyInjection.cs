using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Weather;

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

        // Weather: ingestion (used by Worker + manual API trigger) and read-only queries.
        services.AddScoped<IWeatherIngestionService, WeatherIngestionService>();
        services.AddScoped<IWeatherQueryService, WeatherQueryService>();
        services.AddSingleton<IValidator<WeatherReadingQuery>, WeatherReadingQueryValidator>();
        services.AddSingleton<IValidator<PagedQuery>, PagedQueryValidator<PagedQuery>>();

        // Auth: login use case (the token issuer and hasher come from Infrastructure).
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();

        return services;
    }
}
