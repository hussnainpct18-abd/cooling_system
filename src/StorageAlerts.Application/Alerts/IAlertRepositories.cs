using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Alerts;

/// <summary>Result of an acknowledge/resolve attempt (decided inside one transaction).</summary>
public enum AlertActionOutcome
{
    Done,
    NotFound,
    AlreadyResolved,
    VersionMismatch
}

/// <summary>Storage of alerts and their events. Implemented with Dapper in Infrastructure.</summary>
public interface IAlertRepository
{
    // ----- used by the rule engine -----

    /// <summary>All unresolved alerts (Open + Acknowledged).</summary>
    Task<IReadOnlyList<Alert>> GetUnresolvedAsync(CancellationToken ct);

    /// <summary>Inserts the alert and its "Raised" event in one transaction. Returns the new id.</summary>
    Task<long> RaiseAsync(Alert alert, AlertEvent raisedEvent, CancellationToken ct);

    /// <summary>"Seen again": count +1, last seen, latest reading, clear checks back to 0.</summary>
    Task RepeatAsync(long alertId, long? latestReadingId, bool fromObservation, DateTime nowUtc, CancellationToken ct);

    /// <summary>Severity up, state back to Open (it needs new attention), plus an "Escalated" event.</summary>
    Task EscalateAsync(long alertId, AlertSeverity newSeverity, long? latestReadingId, bool fromObservation,
        AlertEvent escalatedEvent, CancellationToken ct);

    /// <summary>One more clear check in a row.</summary>
    Task AddClearCheckAsync(long alertId, DateTime nowUtc, CancellationToken ct);

    /// <summary>System resolve (user = null) plus a "Resolved" event. False if it was already resolved.</summary>
    Task<bool> AutoResolveAsync(long alertId, ResolutionReason reason, AlertEvent resolvedEvent, CancellationToken ct);

    // ----- used by the API -----

    Task<(IReadOnlyList<AlertListItem> Items, long Total)> SearchAsync(AlertQuery query, CancellationToken ct);

    Task<AlertListItem?> GetListItemAsync(long id, CancellationToken ct);

    /// <summary>Snapshot JSON, reading ids and run id of one alert.</summary>
    Task<Alert?> GetByIdAsync(long id, CancellationToken ct);

    /// <summary>Timeline, oldest first, with the actor's display name.</summary>
    Task<IReadOnlyList<AlertEventResponse>> GetEventsAsync(long alertId, CancellationToken ct);

    Task<AlertSummaryResponse> GetSummaryAsync(DateTime serverTimeUtc, CancellationToken ct);

    /// <summary>State -> Acknowledged + an "Acknowledged" event (row locked, so two clicks cannot race).</summary>
    Task<AlertActionOutcome> AcknowledgeAsync(long alertId, int userId, string? note, int? expectedVersion,
        DateTime nowUtc, CancellationToken ct);

    /// <summary>State -> Resolved (Manual) + a "Resolved" event.</summary>
    Task<AlertActionOutcome> ResolveAsync(long alertId, int userId, string note, int? expectedVersion,
        DateTime nowUtc, CancellationToken ct);
}

/// <summary>Storage of rule-engine runs.</summary>
public interface IAlertEvaluationRunRepository
{
    Task<long> CreateAsync(AlertEvaluationRun run, CancellationToken ct);

    Task CompleteAsync(AlertEvaluationRun run, CancellationToken ct);

    /// <summary>Newest first.</summary>
    Task<PagedResult<AlertEvaluationRun>> GetPageAsync(EvaluationRunQuery query, CancellationToken ct);
}

/// <summary>The alert_rules table (settings of the rules in AlertRules.cs).</summary>
public interface IAlertRuleRepository
{
    /// <summary>Every rule, in display order, with the name of who changed it last.</summary>
    Task<IReadOnlyList<(AlertRule Rule, string? UpdatedByName)>> GetAllAsync(CancellationToken ct);

    Task<bool> UpdateAsync(AlertRule rule, CancellationToken ct);
}
