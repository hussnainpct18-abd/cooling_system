using StorageAlerts.Application.Common;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Alerts;

/// <summary>Sort orders for GET /api/alerts (a fixed list, so no SQL text ever comes from the client).</summary>
public enum AlertSort
{
    /// <summary>Newest raised first (default).</summary>
    RaisedDesc,
    /// <summary>Critical first, then newest raised.</summary>
    SeverityDesc
}

/// <summary>Filters for GET /api/alerts. All optional. Repeat a list filter: ?state=Open&amp;state=Acknowledged.</summary>
public sealed record AlertQuery : PagedQuery
{
    /// <summary>Only these states (none = all states).</summary>
    public List<AlertState> State { get; init; } = [];

    /// <summary>Only these severities.</summary>
    public List<AlertSeverity> Severity { get; init; } = [];

    /// <summary>Only these condition families.</summary>
    public List<ConditionFamily> Family { get; init; } = [];

    public int? LocationId { get; init; }

    public int? RoomId { get; init; }

    /// <summary>raised_at_utc &gt;= this (UTC).</summary>
    public DateTime? RaisedFromUtc { get; init; }

    /// <summary>raised_at_utc &lt; this (UTC). Exclusive, so "to = next local midnight" includes the whole day.</summary>
    public DateTime? RaisedToUtc { get; init; }

    /// <summary>Text in the room code, room name or summary (max 100 characters).</summary>
    public string? Search { get; init; }

    /// <summary>
    /// Only alerts changed AFTER this time (UTC). For polling: send the serverTimeUtc of the previous
    /// response. Changed alerts come back whatever their state, so a client can also see resolutions.
    /// </summary>
    public DateTime? ChangedSinceUtc { get; init; }

    public AlertSort Sort { get; init; } = AlertSort.RaisedDesc;
}

/// <summary>One alert in a list (also the header of the detail).</summary>
/// <remarks>
/// <c>IsForecast</c>: True while only forecasts triggered it; ExpectedAtUtc is then the hour it is expected.<br/>
/// <c>Version</c>: Send it back as expectedVersion when acknowledging/resolving (409 if it changed).<br/>
/// </remarks>
public sealed record AlertListItem(
    long Id,
    int RoomId,
    string RoomCode,
    string RoomName,
    int LocationId,
    string LocationName,
    string TimeZone,
    ConditionFamily Family,
    AlertSeverity Severity,
    AlertState State,
    string RuleCode,
    string Summary,
    DateTime RaisedAtUtc,
    DateTime LastSeenAtUtc,
    DateTime UpdatedAtUtc,
    int OccurrenceCount,
    int ConsecutiveClearChecks,
    bool IsForecast,
    DateTime? ExpectedAtUtc,
    DateTime? ResolvedAtUtc,
    ResolutionReason? ResolutionReason,
    int Version);

/// <summary>Response of GET /api/alerts: one page plus the server's clock for the next poll.</summary>
/// <remarks>
/// <c>ServerTimeUtc</c>: Send this as changedSinceUtc next time. It is a few seconds early on purpose (an overlap), so a change saved while this request ran is never missed; merging twice is harmless.<br/>
/// </remarks>
public sealed record AlertListResponse(
    IReadOnlyList<AlertListItem> Items,
    int Page,
    int PageSize,
    long TotalCount,
    int TotalPages,
    DateTime ServerTimeUtc);

/// <summary>One timeline entry.</summary>
/// <remarks>
/// <c>ActorName</c>: Display name of the user, or null when the system did it.<br/>
/// </remarks>
public sealed record AlertEventResponse(
    long Id,
    AlertEventType Type,
    DateTime AtUtc,
    int? UserId,
    string? ActorName,
    AlertSeverity? FromSeverity,
    AlertSeverity? ToSeverity,
    string? Note,
    long? EvaluationRunId);

/// <summary>Response of GET /api/alerts/{id}: everything an inspector needs.</summary>
/// <remarks>
/// <c>Snapshot</c>: Values, limit and formula AT THE TIME it was raised (never changed later).<br/>
/// <c>ClearChecksToResolve</c>: Current setting: clear checks in a row before auto-resolve.<br/>
/// </remarks>
public sealed record AlertDetailResponse(
    AlertListItem Alert,
    AlertSnapshot Snapshot,
    WeatherReadingResponse? FirstReading,
    WeatherReadingResponse? LatestReading,
    IReadOnlyList<AlertEventResponse> Events,
    int ClearChecksToResolve,
    long RaisedByEvaluationRunId,
    string? ResolvedByName);

/// <summary>Count per condition family (unresolved alerts).</summary>
public sealed record FamilyCount(ConditionFamily Family, int Count);

/// <summary>Response of GET /api/alerts/summary (KPI chips and the dock badge).</summary>
/// <remarks>
/// <c>CriticalOpen</c>: State Open and severity Critical.<br/>
/// <c>WarningOpen</c>: State Open and severity Warning.<br/>
/// <c>Acknowledged</c>: State Acknowledged (any severity).<br/>
/// <c>ByFamily</c>: Unresolved alerts (Open + Acknowledged) per family.<br/>
/// </remarks>
public sealed record AlertSummaryResponse(
    int CriticalOpen,
    int WarningOpen,
    int Acknowledged,
    IReadOnlyList<FamilyCount> ByFamily,
    DateTime ServerTimeUtc);

/// <summary>Body of POST /api/alerts/{id}/acknowledge.</summary>
public sealed record AcknowledgeAlertRequest
{
    /// <summary>Optional note, max 500 characters.</summary>
    public string? Note { get; init; }

    /// <summary>Optional: the version you saw. If the alert changed since, you get 409.</summary>
    public int? ExpectedVersion { get; init; }
}

/// <summary>Body of POST /api/alerts/{id}/resolve.</summary>
public sealed record ResolveAlertRequest
{
    /// <summary>Required note (what was done), 1-500 characters.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>Optional: the version you saw. If the alert changed since, you get 409.</summary>
    public int? ExpectedVersion { get; init; }
}

/// <summary>Filters for GET /api/alerts/evaluations.</summary>
public sealed record EvaluationRunQuery : PagedQuery
{
    /// <summary>Only runs started by this weather fetch run (links a fetch run to its evaluation).</summary>
    public long? FetchRunId { get; init; }
}

/// <summary>One rule-engine run.</summary>
public sealed record EvaluationRunResponse(
    long Id,
    EvaluationTrigger TriggerType,
    long? FetchRunId,
    EvaluationRunStatus Status,
    DateTime StartedAtUtc,
    DateTime? FinishedAtUtc,
    int RoomsEvaluated,
    int AlertsRaised,
    int AlertsEscalated,
    int AlertsRepeated,
    int AlertsResolved,
    string? ErrorSummary);

/// <summary>What one evaluation did to one alert.</summary>
public enum AlertChangeType
{
    Raised,
    Escalated,
    Repeated,
    Resolved
}

/// <summary>One alert changed by an evaluation (shown by the demo tool, with a link to the alert).</summary>
public sealed record AlertChange(long AlertId, string RoomCode, ConditionFamily Family, AlertSeverity Severity,
    AlertChangeType Change);

/// <summary>A finished evaluation: the run row plus the alerts it changed (clear checks are not listed).</summary>
public sealed record EvaluationResult(EvaluationRunResponse Run, IReadOnlyList<AlertChange> Changes);
