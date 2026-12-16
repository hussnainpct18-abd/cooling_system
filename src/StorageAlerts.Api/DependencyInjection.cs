using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.OpenApi.Models;
using StorageAlerts.Api.ErrorHandling;

namespace StorageAlerts.Api;

/// <summary>Registers the web-specific services: controllers, errors, Swagger.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        // Enums are sent as names ("Succeeded", "Forecast"), not numbers: readable and stable for clients.
        services.AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            // Bad JSON / wrong types / unknown enum values: the same 400 shape as our validation errors.
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = ProblemDetailsSetup.InvalidModelState);

        // Every error response uses the ProblemDetails format (RFC 7807) with "traceId" and "correlationId".
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsSetup.Customize);
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Storage & Weather Alerts API",
                Version = "v1",
                Description =
                    "Manages cold storage locations, rooms, stock and weather-based alerts. " +
                    "Weather is pulled per location from Open-Meteo; a rule engine compares it with " +
                    "each room's temperature/humidity requirements and raises Warning/Critical alerts. " +
                    "All times are UTC."
            });

            // Show the /// XML comments from the Api AND Application projects in Swagger.
            foreach (var assemblyName in new[]
                     {
                         Assembly.GetExecutingAssembly().GetName().Name,
                         typeof(Application.DependencyInjection).Assembly.GetName().Name
                     })
            {
                var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{assemblyName}.xml");
                if (File.Exists(xmlPath))
                {
                    options.IncludeXmlComments(xmlPath);
                }
            }

            // TODO (Auth milestone): add JWT "Authorize" button here with
            // options.AddSecurityDefinition("Bearer", ...) and options.AddSecurityRequirement(...).
        });

        return services;
    }
}
