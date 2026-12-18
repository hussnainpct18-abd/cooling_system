using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Application.Stock;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Alerts;

/// <summary>Runs the rule engine once over every active room.</summary>
public interface IAlertEvaluationService
{
    Task<EvaluationResult> EvaluateAsync(EvaluationTrigger trigger, long? fetchRunId, CancellationToken ct);
}

/// <summary>
/// The rule engine run: load rooms, their current requirement, the products in stock, the rule settings,
/// weather and open alerts; work out each room's <see cref="EffectiveConditions"/>; ask
/// <see cref="AlertRules"/> what is wrong and <see cref="AlertLifecycle"/> what to do, then save each decision.
/// One run at a time (database lock), so two runs can never raise the same alert twice
/// (and the UNIQUE open_key in MySQL is the second safety net).
/// </summary>
public sealed class AlertEvaluationService : IAlertEvaluationService
{
    public const string LockName = "alert_evaluation";

    /// <summary>Same JSON options for writing and reading snapshots (enums as names, camelCase).</summary>
    public static readonly JsonSerializerOptions SnapshotJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private readonly IRoomRepository _rooms;
    private readonly IRoomRequirementRepository _requirements;
    private readonly IStockRepository _stock;
    private readonly IAlertRuleRepository _rules;
    private readonly IWeatherReadingRepository _readings;
    private readonly IWeatherFetchRunRepository _fetchRuns;
    private readonly IAlertRepository _alerts;
    private readonly IAlertEvaluationRunRepository _runs;
    private readonly IDistributedLock _lock;
    private readonly AlertOptions _options;
    private readonly WeatherOptions _weatherOptions;
    private readonly TimeProvider _clock;
    private readonly ILogger<AlertEvaluationService> _logger;

    public AlertEvaluationService(
        IRoomRepository rooms,
        IRoomRequirementRepository requirements,
        IStockRepository stock,
        IAlertRuleRepository rules,
        IWeatherReadingRepository readings,
        IWeatherFetchRunRepository fetchRuns,
        IAlertRepository alerts,
        IAlertEvaluationRunRepository runs,
        IDistributedLock distributedLock,
        IOptions<AlertOptions> options,
        IOptions<WeatherOptions> weatherOptions,
        TimeProvider clock,
        ILogger<AlertEvaluationService> logger)
    {
        _rooms = rooms;
        _requirements = requirements;
        _stock = stock;
        _rules = rules;
        _readings = readings;
        _fetchRuns = fetchRuns;
        _alerts = alerts;
        _runs = runs;
        _lock = distributedLock;
        _options = options.Value;
        _weatherOptions = weatherOptions.Value;
        _clock = clock;
        _logger = logger;
    }

    public async Task<EvaluationResult> EvaluateAsync(EvaluationTrigger trigger, long? fetchRunId, CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var run = new AlertEvaluationRun { TriggerType = trigger, FetchRunId = fetchRunId, StartedAtUtc = now };

        await using var runLock = await _lock.TryAcquireAsync(LockName, ct);
        if (runLock is null)
        {
            run.Status = EvaluationRunStatus.Skipped;
            run.FinishedAtUtc = now;
            run.ErrorSummary = "Another evaluation is already in progress.";
            run.Id = await _runs.CreateAsync(run, ct);
            _logger.LogWarning("Evaluation {RunId} ({Trigger}) skipped: another evaluation holds the lock.", run.Id, trigger);
            return new EvaluationResult(ToResponse(run), []);
        }

        run.Status = EvaluationRunStatus.Running;
        run.Id = await _runs.CreateAsync(run, ct);
        var changes = new List<AlertChange>();

        try
        {
            await EvaluateAllRoomsAsync(run, changes, now, ct);
            run.Status = EvaluationRunStatus.Succeeded;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Evaluation {RunId} failed.", run.Id);
            run.Status = EvaluationRunStatus.Failed;
            run.ErrorSummary = ex.Message.Length <= 1000 ? ex.Message : ex.Message[..997] + "...";
        }

        run.FinishedAtUtc = _clock.GetUtcNow().UtcDateTime;
        await _runs.CompleteAsync(run, CancellationToken.None);

        _logger.LogInformation(
            "Evaluation {RunId} ({Trigger}) {Status}: {Rooms} rooms, raised {Raised}, escalated {Escalated}, repeated {Repeated}, resolved {Resolved}.",
            run.Id, trigger, run.Status, run.RoomsEvaluated, run.AlertsRaised, run.AlertsEscalated, run.AlertsRepeated,
            run.AlertsResolved);

        return new EvaluationResult(ToResponse(run), changes);
    }

    private async Task EvaluateAllRoomsAsync(AlertEvaluationRun run, List<AlertChange> changes, DateTime now,
        CancellationToken ct)
    {
        // Everything is loaded once per run, not once per room.
        var rooms = await _rooms.GetEvaluableAsync(ct); // not deleted, status Active, location active
        var requirements = await _requirements.GetCurrentForAllAsync(now, ct);
        var stock = (await _stock.GetStockAsync(null, now, ct)).ToLookup(s => s.RoomId);
        var rules = (await _rules.GetAllAsync(ct)).ToDictionary(r => r.Rule.Code, r => r.Rule);
        var openAlerts = (await _alerts.GetUnresolvedAsync(ct)).ToDictionary(a => (a.RoomId, a.Family));

        // Forecasts are loaded up to the longest lookahead of the switched-on forecast rules.
        var horizonHours = rules.Values.Where(r => r.IsActive && r.LookaheadHours is not null)
            .Select(r => r.LookaheadHours!.Value).DefaultIfEmpty(1).Max();

        // Weather is loaded ONCE per location (all rooms in a city share it).
        var weatherByLocation = new Dictionary<int, LocationWeather>();

        foreach (var room in rooms)
        {
            if (!requirements.TryGetValue(room.Id, out var requirement))
            {
                _logger.LogWarning("Room {Code} has no requirement yet: not evaluated.", room.Code);
                continue;
            }

            if (!weatherByLocation.TryGetValue(room.LocationId, out var weather))
            {
                weather = await LoadWeatherAsync(room.LocationId, now, horizonHours, ct);
                weatherByLocation[room.LocationId] = weather;
            }

            var conditions = RoomConditions.Calculate(room, requirement, stock[room.Id].Select(RoomService.ToStocked));
            foreach (var result in AlertRules.Evaluate(room, conditions, weather, rules, now))
            {
                openAlerts.TryGetValue((room.Id, result.Family), out var open);
                var decision = AlertLifecycle.Decide(result, open, _options.ClearChecksToResolve);
                var change = await ApplyAsync(decision, run, room, result, open, now, ct);
                if (change is not null) changes.Add(change);
            }

            run.RoomsEvaluated++;
        }
    }

    private async Task<LocationWeather> LoadWeatherAsync(int locationId, DateTime now, int horizonHours,
        CancellationToken ct)
    {
        var lastFetch = await _fetchRuns.GetLastSuccessfulFetchAsync(locationId, ct);
        int? age = lastFetch is null ? null : (int)(now - lastFetch.Value).TotalMinutes;
        var isStale = age is null || age > _weatherOptions.StaleAfterMinutes;

        var observation = await _readings.GetLatestObservationAsync(locationId, ct);
        var startOfHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);
        var horizonEnd = now.AddHours(horizonHours);
        var forecast = (await _readings.GetLatestForecastAsync(locationId, startOfHour, ct))
            .Where(f => f.ValidAtUtc <= horizonEnd)
            .ToList();

        return new LocationWeather(isStale, age, _weatherOptions.StaleAfterMinutes, observation, forecast);
    }

    /// <summary>Saves one decision. Returns what changed for the run's result (null for "nothing" / clear check).</summary>
    private async Task<AlertChange?> ApplyAsync(AlertDecision decision, AlertEvaluationRun run, Room room,
        FamilyResult result, Alert? open, DateTime now, CancellationToken ct)
    {
        var finding = result.Finding;
        var fromObservation = finding?.Reading?.ReadingType == ReadingType.Observation;

        switch (decision)
        {
            case AlertDecision.Raise:
            {
                var alert = new Alert
                {
                    RoomId = room.Id,
                    Family = finding!.Family,
                    Severity = finding.Severity,
                    State = AlertState.Open,
                    RuleCode = finding.Snapshot.RuleCode,
                    Summary = finding.Snapshot.Explanation,
                    RaisedAtUtc = now,
                    LastSeenAtUtc = now,
                    UpdatedAtUtc = now,
                    OccurrenceCount = 1,
                    ForecastOnly = finding.Reading?.ReadingType == ReadingType.Forecast,
                    ExpectedAtUtc = finding.Reading?.ReadingType == ReadingType.Forecast ? finding.Reading.ValidAtUtc : null,
                    FirstReadingId = finding.Reading?.Id,
                    LatestReadingId = finding.Reading?.Id,
                    SnapshotJson = JsonSerializer.Serialize(finding.Snapshot, SnapshotJson),
                    RaisedByEvaluationRunId = run.Id
                };
                var id = await _alerts.RaiseAsync(alert, new AlertEvent
                {
                    EventType = AlertEventType.Raised,
                    AtUtc = now,
                    ToSeverity = finding.Severity,
                    Note = finding.Snapshot.Explanation,
                    EvaluationRunId = run.Id
                }, ct);
                run.AlertsRaised++;
                return new AlertChange(id, room.Code, finding.Family, finding.Severity, AlertChangeType.Raised);
            }

            case AlertDecision.Escalate:
                await _alerts.EscalateAsync(open!.Id, finding!.Severity, finding.Reading?.Id, fromObservation,
                    new AlertEvent
                    {
                        AlertId = open.Id,
                        EventType = AlertEventType.Escalated,
                        AtUtc = now,
                        FromSeverity = open.Severity,
                        ToSeverity = finding.Severity,
                        Note = finding.Snapshot.Explanation,
                        EvaluationRunId = run.Id
                    }, ct);
                run.AlertsEscalated++;
                return new AlertChange(open.Id, room.Code, open.Family, finding.Severity, AlertChangeType.Escalated);

            case AlertDecision.Repeat:
                await _alerts.RepeatAsync(open!.Id, finding!.Reading?.Id, fromObservation, now, ct);
                run.AlertsRepeated++;
                return new AlertChange(open.Id, room.Code, open.Family, open.Severity, AlertChangeType.Repeated);

            case AlertDecision.ClearCheck:
                await _alerts.AddClearCheckAsync(open!.Id, now, ct);
                return null;

            case AlertDecision.AutoResolve:
                var resolved = await _alerts.AutoResolveAsync(open!.Id, AlertLifecycle.AutoResolveReason(open),
                    new AlertEvent
                    {
                        AlertId = open.Id,
                        EventType = AlertEventType.Resolved,
                        AtUtc = now,
                        Note = $"No problem found in {_options.ClearChecksToResolve} checks in a row.",
                        EvaluationRunId = run.Id
                    }, ct);
                if (!resolved) return null; // a manager resolved it a moment ago
                run.AlertsResolved++;
                return new AlertChange(open.Id, room.Code, open.Family, open.Severity, AlertChangeType.Resolved);

            default:
                return null;
        }
    }

    public static EvaluationRunResponse ToResponse(AlertEvaluationRun r) => new(
        r.Id, r.TriggerType, r.FetchRunId, r.Status, r.StartedAtUtc, r.FinishedAtUtc, r.RoomsEvaluated,
        r.AlertsRaised, r.AlertsEscalated, r.AlertsRepeated, r.AlertsResolved, r.ErrorSummary);
}
