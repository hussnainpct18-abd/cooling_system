using StorageAlerts.Api;
using StorageAlerts.Application;
using StorageAlerts.Infrastructure;
using StorageAlerts.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ---- 1. Register services, one line per layer ----
builder.Services.AddApplication();                         // services, validators
builder.Services.AddInfrastructure(builder.Configuration); // Dapper repositories, MySQL, DbUp, health check
builder.Services.AddApi();                                 // controllers, ProblemDetails, Swagger

var app = builder.Build();

// ---- 2. Create/upgrade the database schema BEFORE accepting requests ----
try
{
    app.Services.GetRequiredService<DatabaseMigrator>().Migrate();
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "Startup stopped: {Message}", ex.Message);
    return 1; // non-zero exit code = startup failed
}

// ---- 3. HTTP pipeline (order matters: each step wraps the ones below it) ----
app.UseExceptionHandler(); // uses GlobalExceptionHandler -> 500 ProblemDetails
app.UseStatusCodePages();  // empty 4xx responses (e.g. unknown URL) also become ProblemDetails

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "Storage & Weather Alerts API");
}

// TODO (Auth milestone): app.UseAuthentication(); app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health"); // "Healthy" (200) or "Unhealthy" (503), checks MySQL

app.Run();
return 0;
