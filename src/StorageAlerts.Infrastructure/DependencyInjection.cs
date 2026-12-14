using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StorageAlerts.Application.Locations;
using StorageAlerts.Infrastructure.Persistence;
using StorageAlerts.Infrastructure.Repositories;

namespace StorageAlerts.Infrastructure;

/// <summary>Registers database access (Dapper + MySQL). Called from Program.cs.</summary>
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

        // GET /health runs this check.
        services.AddHealthChecks().AddCheck<MySqlHealthCheck>("mysql");

        return services;
    }
}
