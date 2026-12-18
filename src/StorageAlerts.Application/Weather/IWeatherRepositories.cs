using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Weather;

/// <summary>Storage of weather readings. Implemented with Dapper in Infrastructure.</summary>
public interface IWeatherReadingRepository
{
    /// <summary>
    /// Inserts all readings of ONE location in ONE transaction (all or nothing).
    /// Duplicates are skipped (INSERT IGNORE). Returns how many rows were really inserted.
    /// </summary>
    Task<int> AddReadingsAsync(IReadOnlyList<WeatherReading> readings, CancellationToken ct);

    /// <summary>Inserts ONE reading (the demo tool) and returns its id.</summary>
    Task<long> AddReadingAsync(WeatherReading reading, CancellationToken ct);

    /// <summary>One reading, or null (alerts point at readings by id).</summary>
    Task<WeatherReading?> GetByIdAsync(long id, CancellationToken ct);

    /// <summary>Filtered, paged list, newest valid_at first.</summary>
    Task<PagedResult<WeatherReading>> SearchAsync(WeatherReadingQuery query, CancellationToken ct);

    /// <summary>The most recently downloaded observation for a location, or null.</summary>
    Task<WeatherReading?> GetLatestObservationAsync(int locationId, CancellationToken ct);

    /// <summary>
    /// The forecast hours from the MOST RECENT download for a location,
    /// limited to hours with valid_at_utc &gt;= <paramref name="fromUtc"/>.
    /// </summary>
    Task<IReadOnlyList<WeatherReading>> GetLatestForecastAsync(int locationId, DateTime fromUtc, CancellationToken ct);
}

/// <summary>Storage of fetch runs and per-location attempts.</summary>
public interface IWeatherFetchRunRepository
{
    /// <summary>Inserts a run and returns its new id.</summary>
    Task<long> CreateRunAsync(WeatherFetchRun run, CancellationToken ct);

    /// <summary>Saves the final status, counters, error summary and finish time.</summary>
    Task CompleteRunAsync(WeatherFetchRun run, CancellationToken ct);

    Task AddAttemptAsync(WeatherFetchAttempt attempt, CancellationToken ct);

    /// <summary>Run history, newest first.</summary>
    Task<PagedResult<WeatherFetchRun>> GetRunsAsync(PagedQuery query, CancellationToken ct);

    Task<WeatherFetchRun?> GetRunByIdAsync(long id, CancellationToken ct);

    Task<IReadOnlyList<WeatherFetchAttempt>> GetAttemptsForRunAsync(long runId, CancellationToken ct);

    /// <summary>When this location was last fetched successfully (UTC), or null if never.</summary>
    Task<DateTime?> GetLastSuccessfulFetchAsync(int locationId, CancellationToken ct);

    /// <summary>Names of ACTIVE locations with no successful fetch since <paramref name="cutoffUtc"/>.</summary>
    Task<IReadOnlyList<string>> GetStaleLocationNamesAsync(DateTime cutoffUtc, CancellationToken ct);
}
