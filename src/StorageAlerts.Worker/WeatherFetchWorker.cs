using Microsoft.Extensions.Options;
using MySqlConnector;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Worker;

/// <summary>
/// The scheduler: runs a weather fetch on startup (optional) and then every IntervalMinutes.
/// A plain BackgroundService + PeriodicTimer: built into .NET, no extra library, nothing hidden.
/// PeriodicTimer never overlaps ticks (the next wait starts after the run finishes), and the
/// database lock in WeatherIngestionService protects against a second Worker or a manual API run.
/// </summary>
public sealed class WeatherFetchWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly WeatherOptions _options;
    private readonly ILogger<WeatherFetchWorker> _logger;

    public WeatherFetchWorker(IServiceScopeFactory scopeFactory, IOptions<WeatherOptions> options,
        ILogger<WeatherFetchWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogWarning("Weather fetching is disabled (Weather:Enabled = false). The worker will do nothing.");
            return;
        }

        _logger.LogInformation("Weather worker started: provider {Provider}, every {Interval} min, run on startup: {RunOnStartup}.",
            _options.Provider, _options.IntervalMinutes, _options.RunOnStartup);

        try
        {
            if (_options.RunOnStartup)
            {
                await RunOnceAsync(stoppingToken);
            }

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_options.IntervalMinutes));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown (Ctrl+C): leave quietly.
        }

        _logger.LogInformation("Weather worker stopped.");
    }

    /// <summary>One run. Never lets an exception escape, so one bad run cannot kill the loop.</summary>
    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Repositories and services are "scoped", so each run gets its own fresh scope.
            await using var scope = _scopeFactory.CreateAsyncScope();
            var ingestion = scope.ServiceProvider.GetRequiredService<IWeatherIngestionService>();

            var summary = await ingestion.RunAsync(FetchTriggerType.Scheduled, stoppingToken);
            _logger.LogInformation("Scheduled weather run {RunId}: {Status}. Next run in {Interval} min.",
                summary.RunId, summary.Status, _options.IntervalMinutes);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw; // shutting down: let ExecuteAsync end the loop
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.NoSuchTable)
        {
            _logger.LogError(
                "Weather tables are missing ({Message}). Start the API once so it can run the database migrations; " +
                "the worker will try again at the next interval.", ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scheduled weather run failed. The worker will try again at the next interval.");
        }
    }
}
