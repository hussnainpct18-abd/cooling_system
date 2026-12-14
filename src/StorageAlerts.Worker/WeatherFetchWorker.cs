namespace StorageAlerts.Worker;

/// <summary>
/// PLACEHOLDER. In a later milestone this will, on a schedule:
/// 1) load all active locations, 2) fetch observations + forecasts from Open-Meteo per location,
/// 3) store WeatherReadings, 4) run the rule engine to raise alerts.
/// For now it only logs that it started, so the project builds and runs.
/// </summary>
public sealed class WeatherFetchWorker : BackgroundService
{
    private readonly ILogger<WeatherFetchWorker> _logger;

    public WeatherFetchWorker(ILogger<WeatherFetchWorker> logger)
    {
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Weather fetch worker started at {TimeUtc:O}. Not implemented yet.", DateTime.UtcNow);
        return Task.CompletedTask;
    }
}
