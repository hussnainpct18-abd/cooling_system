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
                    "Manages cold storage locations and pulls weather per location from Open-Meteo " +
                    "(observations + hourly forecast, with run history and freshness). " +
                    "Log in with POST /api/auth/login, then click Authorize. All times are UTC."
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

            // C# "string" (not "string?") becomes a REQUIRED, non-nullable field in swagger.json, so the
            // TypeScript types generated for the frontend are exact (string, not string | null).
            options.SupportNonNullableReferenceTypes();
            options.NonNullableReferenceTypesAsRequired();

            // The "Authorize" button: paste the accessToken from POST /api/auth/login.
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Paste the accessToken from POST /api/auth/login (without the word Bearer)."
            });
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                }] = []
            });
        });

        return services;
    }
}
