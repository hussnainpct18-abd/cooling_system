using FluentValidation;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Weather;

/// <summary>Read-only use cases for weather data (the API endpoints).</summary>
public interface IWeatherQueryService
{
    Task<ServiceResult<PagedResult<WeatherReadingResponse>>> SearchReadingsAsync(WeatherReadingQuery query,
        CancellationToken ct);

    Task<ServiceResult<LatestWeatherResponse>> GetLatestAsync(int locationId, CancellationToken ct);

    Task<ServiceResult<PagedResult<WeatherFetchRunSummary>>> GetFetchRunsAsync(PagedQuery query, CancellationToken ct);

    Task<ServiceResult<WeatherFetchRunDetails>> GetFetchRunAsync(long runId, CancellationToken ct);
}

/// <summary>
/// Validates queries, reads via repository interfaces, maps entities to DTOs.
/// Times are stored and returned in UTC; local time is added ONLY as an extra display field.
/// </summary>
public sealed class WeatherQueryService : IWeatherQueryService
{
    private readonly IWeatherReadingRepository _readings;
    private readonly IWeatherFetchRunRepository _runs;
    private readonly ILocationRepository _locations;
    private readonly IValidator<WeatherReadingQuery> _readingQueryValidator;
    private readonly IValidator<PagedQuery> _pagedQueryValidator;
    private readonly WeatherOptions _options;

    public WeatherQueryService(
        IWeatherReadingRepository readings,
        IWeatherFetchRunRepository runs,
        ILocationRepository locations,
        IValidator<WeatherReadingQuery> readingQueryValidator,
        IValidator<PagedQuery> pagedQueryValidator,
        IOptions<WeatherOptions> options)
    {
        _readings = readings;
        _runs = runs;
        _locations = locations;
        _readingQueryValidator = readingQueryValidator;
        _pagedQueryValidator = pagedQueryValidator;
        _options = options.Value;
    }

    public async Task<ServiceResult<PagedResult<WeatherReadingResponse>>> SearchReadingsAsync(
        WeatherReadingQuery query, CancellationToken ct)
    {
        var validation = await _readingQueryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<PagedResult<WeatherReadingResponse>>.Invalid(validation.ToErrorDictionary());
        }

        // A date without "Z" is treated as UTC (our API speaks UTC only).
        var normalised = query with { FromUtc = AsUtc(query.FromUtc), ToUtc = AsUtc(query.ToUtc) };
        var page = await _readings.SearchAsync(normalised, ct);

        return ServiceResult<PagedResult<WeatherReadingResponse>>.Success(
            new PagedResult<WeatherReadingResponse>(
                page.Items.Select(r => ToResponse(r, null)).ToList(), page.Page, page.PageSize, page.TotalCount));
    }

    public async Task<ServiceResult<LatestWeatherResponse>> GetLatestAsync(int locationId, CancellationToken ct)
    {
        var location = await _locations.GetByIdAsync(locationId, ct);
        if (location is null)
        {
            return ServiceResult<LatestWeatherResponse>.NotFound($"Location with id {locationId} was not found.");
        }

        var nowUtc = DateTime.UtcNow;
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone);

        // Freshness: data older than StaleAfterMinutes (or none at all) is UNKNOWN, not "safe".
        var lastFetch = await _runs.GetLastSuccessfulFetchAsync(locationId, ct);
        int? ageMinutes = lastFetch is null ? null : (int)(nowUtc - lastFetch.Value).TotalMinutes;
        var isStale = ageMinutes is null || ageMinutes > _options.StaleAfterMinutes;
        var freshness = new WeatherFreshness(lastFetch, ageMinutes, isStale, _options.StaleAfterMinutes);

        var observation = await _readings.GetLatestObservationAsync(locationId, ct);
        var startOfCurrentHour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
        var forecast = await _readings.GetLatestForecastAsync(locationId, startOfCurrentHour, ct);

        return ServiceResult<LatestWeatherResponse>.Success(new LatestWeatherResponse(
            location.Id,
            location.Name,
            location.TimeZone,
            freshness,
            observation is null ? null : ToResponse(observation, timeZone),
            forecast.Select(f => ToResponse(f, timeZone)).ToList()));
    }

    public async Task<ServiceResult<PagedResult<WeatherFetchRunSummary>>> GetFetchRunsAsync(PagedQuery query,
        CancellationToken ct)
    {
        var validation = await _pagedQueryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<PagedResult<WeatherFetchRunSummary>>.Invalid(validation.ToErrorDictionary());
        }

        var page = await _runs.GetRunsAsync(query, ct);
        return ServiceResult<PagedResult<WeatherFetchRunSummary>>.Success(
            new PagedResult<WeatherFetchRunSummary>(
                page.Items.Select(ToSummary).ToList(), page.Page, page.PageSize, page.TotalCount));
    }

    public async Task<ServiceResult<WeatherFetchRunDetails>> GetFetchRunAsync(long runId, CancellationToken ct)
    {
        var run = await _runs.GetRunByIdAsync(runId, ct);
        if (run is null)
        {
            return ServiceResult<WeatherFetchRunDetails>.NotFound($"Weather fetch run with id {runId} was not found.");
        }

        var attempts = await _runs.GetAttemptsForRunAsync(runId, ct);
        return ServiceResult<WeatherFetchRunDetails>.Success(new WeatherFetchRunDetails(
            ToSummary(run),
            attempts.Select(a => new WeatherFetchAttemptResponse(
                a.Id, a.LocationId, a.Succeeded, a.HttpStatus, a.DurationMs, a.ReadingsStored,
                a.ErrorMessage, a.CreatedAtUtc)).ToList()));
    }

    // ---------- helpers ----------

    private static WeatherReadingResponse ToResponse(WeatherReading r, TimeZoneInfo? timeZone) =>
        new(r.Id, r.LocationId, r.FetchRunId, r.ReadingType, r.ValidAtUtc, r.FetchedAtUtc,
            r.TemperatureC, r.HumidityPct, r.Source)
        {
            // Converted for DISPLAY only, e.g. 2026-12-15T13:00:00+05:00 for Asia/Karachi.
            ValidAtLocal = timeZone is null
                ? null
                : TimeZoneInfo.ConvertTime(new DateTimeOffset(r.ValidAtUtc, TimeSpan.Zero), timeZone)
        };

    private static WeatherFetchRunSummary ToSummary(WeatherFetchRun r) => new(
        r.Id, r.TriggerType, r.Status, r.StartedAtUtc, r.FinishedAtUtc,
        r.LocationsTotal, r.LocationsSucceeded, r.LocationsFailed, r.ReadingsStored, r.ErrorSummary);

    private static DateTime? AsUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Utc } v => v,
        { Kind: DateTimeKind.Local } v => v.ToUniversalTime(),
        var v => DateTime.SpecifyKind(v.Value, DateTimeKind.Utc)
    };
}
