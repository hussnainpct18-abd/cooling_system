using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Demo;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Products;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Application.Stock;
using StorageAlerts.Application.Weather;
using StorageAlerts.Infrastructure.Auth;
using StorageAlerts.Infrastructure.Persistence;
using StorageAlerts.Infrastructure.Repositories;
using StorageAlerts.Infrastructure.Weather;
using StorageAlerts.Infrastructure.Weather.OpenMeteo;

namespace StorageAlerts.Infrastructure;

/// <summary>Registers database access (Dapper + MySQL) and the weather provider. Called from Program.cs.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'ConnectionStrings:Default' is missing. See README > Getting started.");
        }

        var databaseOptions = configuration.GetSection("Database").Get<DatabaseOptions>() ?? new DatabaseOptions();

        // created_at_utc -> CreatedAtUtc, country_code -> CountryCode, ...
        DefaultTypeMap.MatchNamesWithUnderscores = true;

        services.AddSingleton<IDbConnectionFactory>(new DbConnectionFactory(connectionString));
        services.AddSingleton(sp => new DatabaseMigrator(
            connectionString,
            databaseOptions,
            sp.GetRequiredService<ILogger<DatabaseMigrator>>()));

        // The Application layer asks for ILocationRepository; here we decide it is the Dapper one.
        services.AddScoped<ILocationRepository, LocationRepository>();

        // Users + password hashing (used by login and by the demo seeder; harmless for the Worker).
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.AddScoped<DemoDataSeeder>();

        AddWeather(services, configuration);
        AddAlerts(services, configuration);

        // The rule engine and the alert service read the clock through TimeProvider (tests can fake it).
        services.TryAddSingleton(TimeProvider.System);

        // GET /health runs these checks.
        services.AddHealthChecks()
            .AddCheck<MySqlHealthCheck>("mysql")
            .AddCheck<WeatherFreshnessHealthCheck>("weather-freshness", failureStatus: HealthStatus.Degraded);

        return services;
    }

    /// <summary>
    /// Token signing. Called by the API only: the Worker never issues tokens, so it does not need a signing key.
    /// </summary>
    public static IServiceCollection AddJwtTokenIssuer(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IAccessTokenIssuer, JwtTokenIssuer>();
        return services;
    }

    private static void AddAlerts(IServiceCollection services, IConfiguration configuration)
    {
        // "Alerts" section -> AlertOptions (clear checks). Rule settings live in the alert_rules table. Checked at startup.
        services.AddOptions<AlertOptions>()
            .Bind(configuration.GetSection(AlertOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.Configure<DemoOptions>(configuration.GetSection(DemoOptions.SectionName));

        services.AddScoped<IRoomRepository, RoomRepository>();
        services.AddScoped<IRoomRequirementRepository, RoomRequirementRepository>();
        services.AddScoped<IStockRepository, StockRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IAlertRuleRepository, AlertRuleRepository>();
        services.AddScoped<IAlertRepository, AlertRepository>();
        services.AddScoped<IAlertEvaluationRunRepository, AlertEvaluationRunRepository>();
    }

    private static void AddWeather(IServiceCollection services, IConfiguration configuration)
    {
        // "Weather" section -> WeatherOptions. [Range]/[Required] are checked when the app starts,
        // so a bad value (e.g. IntervalMinutes = 0) stops startup with a clear message.
        services.AddOptions<WeatherOptions>()
            .Bind(configuration.GetSection(WeatherOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IWeatherReadingRepository, WeatherReadingRepository>();
        services.AddScoped<IWeatherFetchRunRepository, WeatherFetchRunRepository>();
        services.AddSingleton<IDistributedLock, MySqlDistributedLock>();

        // Typed HttpClient for Open-Meteo, wrapped in the Polly resilience pipeline.
        services.AddOpenMeteoHttpClient();

        // Which provider does the Application layer get? Decided by ONE config value.
        if (configuration[$"{WeatherOptions.SectionName}:Provider"] == "Fake")
        {
            services.AddSingleton<IWeatherProvider, FakeWeatherProvider>();
        }
        else
        {
            services.AddTransient<IWeatherProvider>(sp => sp.GetRequiredService<OpenMeteoWeatherProvider>());
        }
    }
}
