using FluentValidation;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Demo;

/// <summary>The "Demo" section. Off by default; only appsettings.Development.json turns it on.</summary>
public sealed class DemoOptions
{
    public const string SectionName = "Demo";

    /// <summary>When false, every /api/demo endpoint answers 404 (as if it did not exist).</summary>
    public bool Enabled { get; set; }
}

/// <summary>Response of GET /api/demo/status (only sent when the demo tool is enabled).</summary>
public sealed record DemoStatusResponse(bool Enabled);

/// <summary>Body of POST /api/demo/weather-readings.</summary>
public sealed record SimulateWeatherRequest
{
    public int LocationId { get; init; }

    public ReadingType ReadingType { get; init; } = ReadingType.Observation;

    /// <summary>When the weather applies (UTC). Empty = now. Must be within the last 24 h or the next 7 days.</summary>
    public DateTime? ValidAtUtc { get; init; }

    /// <summary>-60 to 60 °C.</summary>
    public decimal TemperatureC { get; init; }

    /// <summary>0 to 100 %.</summary>
    public decimal HumidityPct { get; init; }
}

/// <summary>What the simulated reading caused.</summary>
public sealed record SimulateWeatherResponse(
    long FetchRunId,
    long ReadingId,
    EvaluationRunResponse Evaluation,
    IReadOnlyList<AlertChange> Changes);

public sealed class SimulateWeatherRequestValidator : AbstractValidator<SimulateWeatherRequest>
{
    public SimulateWeatherRequestValidator()
    {
        RuleFor(x => x.LocationId).GreaterThan(0);
        RuleFor(x => x.ReadingType).IsInEnum();
        RuleFor(x => x.TemperatureC).InclusiveBetween(-60m, 60m);
        RuleFor(x => x.HumidityPct).InclusiveBetween(0m, 100m);
        RuleFor(x => x.ValidAtUtc)
            .Must(v => v is null || (v.Value >= DateTime.UtcNow.AddDays(-1) && v.Value <= DateTime.UtcNow.AddDays(7)))
            .WithMessage("validAtUtc must be within the last 24 hours or the next 7 days.");
    }
}

/// <summary>Inserts one simulated reading and runs the rule engine on it.</summary>
public interface IDemoWeatherService
{
    Task<ServiceResult<SimulateWeatherResponse>> SimulateAsync(SimulateWeatherRequest request, CancellationToken ct);
}

/// <summary>
/// For the live demo: the reading goes through the SAME path as real data (a fetch run of type
/// Simulated, an attempt, an append-only reading with source "simulation"), then the SAME rule engine
/// runs. So the demo shows the real behaviour, nothing is faked in the UI.
/// </summary>
public sealed class DemoWeatherService : IDemoWeatherService
{
    public const string SimulationSource = "simulation";

    private readonly ILocationRepository _locations;
    private readonly IWeatherReadingRepository _readings;
    private readonly IWeatherFetchRunRepository _fetchRuns;
    private readonly IAlertEvaluationService _evaluation;
    private readonly IValidator<SimulateWeatherRequest> _validator;
    private readonly TimeProvider _clock;

    public DemoWeatherService(ILocationRepository locations, IWeatherReadingRepository readings,
        IWeatherFetchRunRepository fetchRuns, IAlertEvaluationService evaluation,
        IValidator<SimulateWeatherRequest> validator, TimeProvider clock)
    {
        _locations = locations;
        _readings = readings;
        _fetchRuns = fetchRuns;
        _evaluation = evaluation;
        _validator = validator;
        _clock = clock;
    }

    public async Task<ServiceResult<SimulateWeatherResponse>> SimulateAsync(SimulateWeatherRequest request,
        CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<SimulateWeatherResponse>.Invalid(validation.ToErrorDictionary());
        }

        if (await _locations.GetByIdAsync(request.LocationId, ct) is null)
        {
            return ServiceResult<SimulateWeatherResponse>.NotFound($"Location with id {request.LocationId} was not found.");
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        var run = new WeatherFetchRun
        {
            TriggerType = FetchTriggerType.Simulated,
            StartedAtUtc = now,
            FinishedAtUtc = now,
            Status = FetchRunStatus.Succeeded,
            LocationsTotal = 1,
            LocationsSucceeded = 1,
            ReadingsStored = 1
        };
        run.Id = await _fetchRuns.CreateRunAsync(run, ct);

        var validAt = request.ValidAtUtc is { } v
            ? (v.Kind == DateTimeKind.Utc ? v : DateTime.SpecifyKind(v, DateTimeKind.Utc))
            : now;
        var readingId = await _readings.AddReadingAsync(new WeatherReading
        {
            LocationId = request.LocationId,
            FetchRunId = run.Id,
            ReadingType = request.ReadingType,
            ValidAtUtc = validAt,
            FetchedAtUtc = now,
            TemperatureC = Math.Round(request.TemperatureC, 2),
            HumidityPct = Math.Round(request.HumidityPct, 2),
            Source = SimulationSource
        }, ct);

        // A successful attempt keeps the city "fresh", like a real fetch would.
        await _fetchRuns.AddAttemptAsync(new WeatherFetchAttempt
        {
            RunId = run.Id,
            LocationId = request.LocationId,
            Succeeded = true,
            DurationMs = 0,
            ReadingsStored = 1,
            CreatedAtUtc = now
        }, ct);

        var result = await _evaluation.EvaluateAsync(EvaluationTrigger.Simulation, run.Id, ct);
        return ServiceResult<SimulateWeatherResponse>.Success(
            new SimulateWeatherResponse(run.Id, readingId, result.Run, result.Changes));
    }
}
