using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Demo;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Products;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Application.Stock;
using StorageAlerts.Application.Users;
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

        // Rooms, requirements, products and stock (Part 3).
        services.AddScoped<RoomAccess>();
        services.AddScoped<IRoomService, RoomService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddSingleton<IValidator<RoomQuery>, RoomQueryValidator>();
        services.AddSingleton<IValidator<CreateRoomRequest>, CreateRoomRequestValidator>();
        services.AddSingleton<IValidator<UpdateRoomRequest>, UpdateRoomRequestValidator>();
        services.AddSingleton<IValidator<ChangeRoomStatusRequest>, ChangeRoomStatusRequestValidator>();
        services.AddSingleton<IValidator<CreateRequirementRequest>, CreateRequirementRequestValidator>();
        services.AddSingleton<IValidator<RecordMovementRequest>, RecordMovementRequestValidator>();
        services.AddSingleton<IValidator<StockMovementQuery>, StockMovementQueryValidator>();
        services.AddSingleton<IValidator<ProductRequest>, ProductRequestValidator>();

        // User management (Administrator).
        services.AddScoped<IUserService, UserService>();
        services.AddSingleton<IValidator<CreateUserRequest>, CreateUserRequestValidator>();
        services.AddSingleton<IValidator<UpdateUserRequest>, UpdateUserRequestValidator>();
        services.AddSingleton<IValidator<ResetPasswordRequest>, ResetPasswordRequestValidator>();

        // The alert rule engine, its editable rule settings, and the alert use cases.
        services.AddScoped<IAlertRuleService, AlertRuleService>();
        services.AddSingleton<IValidator<UpdateAlertRuleRequest>, UpdateAlertRuleRequestValidator>();
        services.AddScoped<IAlertEvaluationService, AlertEvaluationService>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddSingleton<IValidator<AlertQuery>, AlertQueryValidator>();
        services.AddSingleton<IValidator<AcknowledgeAlertRequest>, AcknowledgeAlertRequestValidator>();
        services.AddSingleton<IValidator<ResolveAlertRequest>, ResolveAlertRequestValidator>();
        services.AddSingleton<IValidator<EvaluationRunQuery>, EvaluationRunQueryValidator>();

        // Demo simulator (the controller refuses with 404 unless Demo:Enabled is true).
        services.AddScoped<IDemoWeatherService, DemoWeatherService>();
        services.AddSingleton<IValidator<SimulateWeatherRequest>, SimulateWeatherRequestValidator>();

        return services;
    }
}
