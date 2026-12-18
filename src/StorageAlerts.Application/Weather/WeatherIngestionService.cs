using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Locations;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Weather;

/// <summary>Downloads and stores weather for every active location (one "run").</summary>
public interface IWeatherIngestionService
{
    Task<WeatherFetchRunSummary> RunAsync(FetchTriggerType trigger, CancellationToken ct);
}

/// <summary>
/// The heart of weather ingestion. Used by the Worker (scheduled) and the API (manual).
/// It only talks to interfaces: no SQL, no HTTP, no Open-Meteo JSON in here.
/// </summary>
public sealed class WeatherIngestionService : IWeatherIngestionService
{
    /// <summary>Name of the database lock that stops two runs from overlapping.</summary>
    public const string LockName = "weather_ingestion";

    private const int MaxErrorLength = 1000;

    private readonly ILocationRepository _locations;
    private readonly IWeatherProvider _provider;
    private readonly IWeatherReadingRepository _readings;
    private readonly IWeatherFetchRunRepository _runs;
    private readonly IDistributedLock _distributedLock;
    private readonly IAlertEvaluationService _evaluation;
    private readonly WeatherOptions _options;
    private readonly ILogger<WeatherIngestionService> _logger;

    public WeatherIngestionService(
        ILocationRepository locations,
        IWeatherProvider provider,
        IWeatherReadingRepository readings,
        IWeatherFetchRunRepository runs,
        IDistributedLock distributedLock,
        IAlertEvaluationService evaluation,
        IOptions<WeatherOptions> options,
        ILogger<WeatherIngestionService> logger)
    {
        _locations = locations;
        _provider = provider;
        _readings = readings;
        _runs = runs;
        _distributedLock = distributedLock;
        _evaluation = evaluation;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<WeatherFetchRunSummary> RunAsync(FetchTriggerType trigger, CancellationToken ct)
    {
        // 1. Only ONE run at a time, across all processes. "await using" releases the lock at the end.
        await using var runLock = await _distributedLock.TryAcquireAsync(LockName, ct);
        if (runLock is null)
        {
            return await RecordSkippedRunAsync(trigger, ct);
        }

        // 2. Record that the run has started (status Running).
        var run = new WeatherFetchRun
        {
            TriggerType = trigger,
            StartedAtUtc = DateTime.UtcNow,
            Status = FetchRunStatus.Running
        };
        run.Id = await _runs.CreateRunAsync(run, ct);
        _logger.LogInformation("Weather run {RunId} ({Trigger}) started.", run.Id, trigger);

        try
        {
            // 3-5. Fetch every active location (in parallel, each one isolated).
            await FetchAllLocationsAsync(run, ct);

            // 6. Decide the final status.
            run.Status = run.LocationsFailed == 0 ? FetchRunStatus.Succeeded
                : run.LocationsSucceeded == 0 ? FetchRunStatus.Failed
                : FetchRunStatus.PartialFailure;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The app is shutting down: still close the run row, so it is not "Running" forever.
            run.Status = FetchRunStatus.Failed;
            run.ErrorSummary = "Run cancelled because the application was shutting down.";
            await FinishRunAsync(run);
            throw;
        }
        catch (Exception ex)
        {
            // Something outside the per-location code failed (e.g. loading locations).
            _logger.LogError(ex, "Weather run {RunId} failed.", run.Id);
            run.Status = FetchRunStatus.Failed;
            run.ErrorSummary = Truncate(ex.Message);
        }

        await FinishRunAsync(run);

        // 7. Run the rule engine on the new data. Also after a FAILED run: stale data must raise StaleData.
        //    An evaluation problem is logged but never turns a good weather run into a failed one.
        try
        {
            await _evaluation.EvaluateAsync(EvaluationTrigger.AfterFetch, run.Id, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Weather run {RunId}: the alert evaluation after it failed.", run.Id);
        }

        return ToSummary(run);
    }

    private async Task FetchAllLocationsAsync(WeatherFetchRun run, CancellationToken ct)
    {
        // One provider call per LOCATION (not per room): 20 cities = 20 calls, however many rooms.
        var locations = await _locations.GetAllAsync(ct);
        run.LocationsTotal = locations.Count;

        // Counters are updated from several threads at once, so we use Interlocked / ConcurrentQueue.
        var succeeded = 0;
        var failed = 0;
        var readingsStored = 0;
        var errors = new ConcurrentQueue<string>();

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = _options.MaxParallelLocations, // gentle with the provider's rate limit
            CancellationToken = ct
        };

        await Parallel.ForEachAsync(locations, parallelOptions, async (location, token) =>
        {
            var attempt = await FetchLocationAsync(run.Id, location, token);
            if (attempt.Succeeded)
            {
                Interlocked.Increment(ref succeeded);
                Interlocked.Add(ref readingsStored, attempt.ReadingsStored);
            }
            else
            {
                Interlocked.Increment(ref failed);
                errors.Enqueue($"{location.Name}: {attempt.ErrorMessage}");
            }
        });

        run.LocationsSucceeded = succeeded;
        run.LocationsFailed = failed;
        run.ReadingsStored = readingsStored;
        if (!errors.IsEmpty)
        {
            run.ErrorSummary = Truncate(string.Join(" | ", errors));
        }
    }

    /// <summary>
    /// Fetches and stores ONE location. Never throws for a provider/database problem: the error is
    /// recorded in the attempt, so one failing city never stops the others.
    /// </summary>
    private async Task<WeatherFetchAttempt> FetchLocationAsync(long runId, Location location, CancellationToken ct)
    {
        var attempt = new WeatherFetchAttempt { RunId = runId, LocationId = location.Id };
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var result = await _provider.GetWeatherAsync((double)location.Latitude, (double)location.Longitude, ct);
            var readings = ToReadings(result, location.Id, runId, fetchedAtUtc: DateTime.UtcNow);
            if (readings.Count == 0)
            {
                throw new WeatherProviderException("Provider returned no valid readings.");
            }

            attempt.ReadingsStored = await _readings.AddReadingsAsync(readings, ct);
            attempt.Succeeded = true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            attempt.Succeeded = false;
            attempt.HttpStatus = (ex as WeatherProviderException)?.HttpStatus;
            attempt.ErrorMessage = Truncate(ex.Message);

            // Expected provider problems: a warning without stack trace. Anything else: full exception.
            if (ex is WeatherProviderException)
                _logger.LogWarning("Weather run {RunId}: {Location} FAILED: {Error}", runId, location.Name, ex.Message);
            else
                _logger.LogError(ex, "Weather run {RunId}: {Location} FAILED unexpectedly.", runId, location.Name);
        }

        attempt.DurationMs = (int)stopwatch.ElapsedMilliseconds;
        attempt.CreatedAtUtc = DateTime.UtcNow;

        if (attempt.Succeeded)
        {
            _logger.LogInformation("Weather run {RunId}: {Location} OK in {DurationMs} ms, {Readings} readings stored.",
                runId, location.Name, attempt.DurationMs, attempt.ReadingsStored);
        }

        try
        {
            // CancellationToken.None: even during shutdown we want the attempt on record.
            await _runs.AddAttemptAsync(attempt, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Weather run {RunId}: could not save the attempt for {Location}.", runId, location.Name);
        }

        return attempt;
    }

    private async Task<WeatherFetchRunSummary> RecordSkippedRunAsync(FetchTriggerType trigger, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var run = new WeatherFetchRun
        {
            TriggerType = trigger,
            StartedAtUtc = now,
            FinishedAtUtc = now,
            Status = FetchRunStatus.Skipped,
            ErrorSummary = "Another weather run is already in progress."
        };
        run.Id = await _runs.CreateRunAsync(run, ct);
        _logger.LogWarning("Weather run {RunId} ({Trigger}) skipped: another run holds the lock.", run.Id, trigger);
        return ToSummary(run);
    }

    private async Task FinishRunAsync(WeatherFetchRun run)
    {
        run.FinishedAtUtc = DateTime.UtcNow;
        await _runs.CompleteRunAsync(run, CancellationToken.None);

        _logger.LogInformation(
            "Weather run {RunId} finished: {Status}. Locations ok {Succeeded}/{Total}, readings stored {Readings}, took {Seconds:0.0} s.",
            run.Id, run.Status, run.LocationsSucceeded, run.LocationsTotal, run.ReadingsStored,
            (run.FinishedAtUtc.Value - run.StartedAtUtc).TotalSeconds);
    }

    /// <summary>Provider values -> rows for weather_readings (rounded to the column's 2 decimals).</summary>
    private static List<WeatherReading> ToReadings(ProviderWeatherResult result, int locationId, long runId,
        DateTime fetchedAtUtc)
    {
        var readings = new List<WeatherReading>();

        if (result.Observation is not null)
        {
            readings.Add(ToReading(result.Observation, ReadingType.Observation));
        }

        readings.AddRange(result.Forecasts.Select(f => ToReading(f, ReadingType.Forecast)));
        return readings;

        WeatherReading ToReading(ProviderReading r, ReadingType type) => new()
        {
            LocationId = locationId,
            FetchRunId = runId,
            ReadingType = type,
            ValidAtUtc = r.ValidAtUtc,
            FetchedAtUtc = fetchedAtUtc,
            TemperatureC = Math.Round(r.TemperatureC, 2),
            HumidityPct = Math.Round(r.HumidityPct, 2),
            Source = result.ProviderName
        };
    }

    private static WeatherFetchRunSummary ToSummary(WeatherFetchRun r) => new(
        r.Id, r.TriggerType, r.Status, r.StartedAtUtc, r.FinishedAtUtc,
        r.LocationsTotal, r.LocationsSucceeded, r.LocationsFailed, r.ReadingsStored, r.ErrorSummary);

    private static string Truncate(string text) =>
        text.Length <= MaxErrorLength ? text : text[..(MaxErrorLength - 3)] + "...";
}
