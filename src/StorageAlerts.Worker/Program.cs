using Microsoft.Extensions.Options;
using StorageAlerts.Application;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Weather;
using StorageAlerts.Infrastructure;
using StorageAlerts.Worker;

// The Worker is a SECOND process next to the API. It reuses exactly the same Application and
// Infrastructure registrations, so the ingestion logic exists only once.
// It does NOT run database migrations: the API owns the schema.
// After every weather run it also runs the alert rule engine (inside WeatherIngestionService).
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<WeatherFetchWorker>();

var host = builder.Build();

try
{
    // Reading .Value runs the [Range]/[Required] checks: a bad "Weather" value
    // (e.g. IntervalMinutes = 0) stops the Worker here with a clear message.
    _ = host.Services.GetRequiredService<IOptions<WeatherOptions>>().Value;
    _ = host.Services.GetRequiredService<IOptions<AlertOptions>>().Value;
}
catch (OptionsValidationException ex)
{
    host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("StorageAlerts.Worker")
        .LogCritical("Startup stopped, invalid configuration: {Message}", ex.Message);
    return 1;
}

host.Run();
return 0;
