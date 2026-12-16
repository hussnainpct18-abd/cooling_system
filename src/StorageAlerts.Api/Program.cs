using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StorageAlerts.Api;
using StorageAlerts.Api.Health;
using StorageAlerts.Api.Middleware;
using StorageAlerts.Application;
using StorageAlerts.Application.Weather;
using StorageAlerts.Infrastructure;
using StorageAlerts.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ---- 1. Register services, one line per layer ----
builder.Services.AddApplication();                         // services, validators
builder.Services.AddInfrastructure(builder.Configuration); // Dapper repositories, MySQL, DbUp, health check
builder.Services.AddApi();                                 // controllers, ProblemDetails, Swagger

var app = builder.Build();

// ---- 2. Check configuration, then create/upgrade the database schema BEFORE accepting requests ----
try
{
    // Reading .Value runs the [Range]/[Required] checks: a bad value (e.g. Weather:IntervalMinutes = 0)
    // stops startup here with a clear message.
    _ = app.Services.GetRequiredService<IOptions<WeatherOptions>>().Value;

    app.Services.GetRequiredService<DatabaseMigrator>().Migrate();
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "Startup stopped: {Message}", ex.Message);
    return 1; // non-zero exit code = startup failed
}

// ---- 3. HTTP pipeline (order matters: each step wraps the ones below it) ----
app.UseMiddleware<CorrelationIdMiddleware>();  // 1st: every later log line and error body gets the id
app.UseMiddleware<RequestLoggingMiddleware>(); // outside the handler, so it logs the FINAL status (500, 503 ...)
app.UseExceptionHandler(); // uses GlobalExceptionHandler -> 400/404/409/422/503/500 ProblemDetails
app.UseStatusCodePages();  // empty 4xx responses (unknown URL, later 401/403) also become ProblemDetails

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "Storage & Weather Alerts API");
}

// TODO (Auth milestone): app.UseAuthentication(); app.UseAuthorization();

app.MapControllers();
// JSON with each check: "mysql" and "weather-freshness". Healthy/Degraded = 200, Unhealthy = 503.
app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });

app.Run();
return 0;
