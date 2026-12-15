using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Weather;

/// <summary>Filters for GET /api/weather/readings. All filters are optional.</summary>
public sealed record WeatherReadingQuery : PagedQuery
{
    /// <summary>Only this location.</summary>
    public int? LocationId { get; init; }

    /// <summary>Observation or Forecast.</summary>
    public ReadingType? Type { get; init; }

    /// <summary>valid_at_utc &gt;= this (UTC, e.g. 2026-12-15T00:00:00Z).</summary>
    public DateTime? FromUtc { get; init; }

    /// <summary>valid_at_utc &lt;= this (UTC).</summary>
    public DateTime? ToUtc { get; init; }
}

/// <summary>One stored weather reading.</summary>
public sealed record WeatherReadingResponse(
    long Id,
    int LocationId,
    long FetchRunId,
    ReadingType ReadingType,
    DateTime ValidAtUtc,
    DateTime FetchedAtUtc,
    decimal TemperatureC,
    decimal HumidityPct,
    string Source)
{
    /// <summary>ValidAtUtc in the location's own time zone. Display only; filled by the "latest" endpoint.</summary>
    public DateTimeOffset? ValidAtLocal { get; init; }
}

/// <summary>How old the newest data for a location is.</summary>
/// <param name="LastSuccessfulFetchUtc">Null if the location was never fetched successfully.</param>
/// <param name="AgeMinutes">Minutes since that fetch (null if never).</param>
/// <param name="IsStale">True if never fetched or older than StaleAfterMinutes: treat as UNKNOWN.</param>
/// <param name="StaleAfterMinutes">The configured limit.</param>
public sealed record WeatherFreshness(
    DateTime? LastSuccessfulFetchUtc,
    int? AgeMinutes,
    bool IsStale,
    int StaleAfterMinutes);

/// <summary>Response of GET /api/locations/{id}/weather/latest.</summary>
public sealed record LatestWeatherResponse(
    int LocationId,
    string LocationName,
    string TimeZone,
    WeatherFreshness Freshness,
    WeatherReadingResponse? Observation,
    IReadOnlyList<WeatherReadingResponse> Forecast);

/// <summary>Summary of one fetch run (returned by the run itself and by the history endpoint).</summary>
public sealed record WeatherFetchRunSummary(
    long RunId,
    FetchTriggerType TriggerType,
    FetchRunStatus Status,
    DateTime StartedAtUtc,
    DateTime? FinishedAtUtc,
    int LocationsTotal,
    int LocationsSucceeded,
    int LocationsFailed,
    int ReadingsStored,
    string? ErrorSummary);

/// <summary>What happened for one location inside a run.</summary>
public sealed record WeatherFetchAttemptResponse(
    long Id,
    int LocationId,
    bool Succeeded,
    int? HttpStatus,
    int DurationMs,
    int ReadingsStored,
    string? ErrorMessage,
    DateTime CreatedAtUtc);

/// <summary>Response of GET /api/weather/fetch-runs/{id}.</summary>
public sealed record WeatherFetchRunDetails(
    WeatherFetchRunSummary Run,
    IReadOnlyList<WeatherFetchAttemptResponse> Attempts);
