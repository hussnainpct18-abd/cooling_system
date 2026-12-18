using Dapper;
using MySqlConnector;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>
/// Dapper implementation of <see cref="IAlertRepository"/>.
/// The rule engine's updates are single, targeted UPDATE statements with "WHERE state &lt;&gt; 'Resolved'",
/// so they can never overwrite what a user just did (e.g. an acknowledge in the same second).
/// row_version only changes when the STATE or SEVERITY changes (not for "Seen +1"), so a user's
/// acknowledge is not refused just because the same problem was seen again.
/// </summary>
public sealed class AlertRepository : IAlertRepository
{
    private const string EntityColumns = """
        SELECT id, room_id, family, severity, state, rule_code, summary, raised_at_utc, last_seen_at_utc,
               updated_at_utc, occurrence_count, consecutive_clear_checks, forecast_only, expected_at_utc,
               first_reading_id, latest_reading_id, snapshot_json, raised_by_evaluation_run_id,
               resolved_at_utc, resolved_by_user_id, resolution_reason, row_version
        FROM alerts
        """;

    // Aliases match the property names of ListRow exactly.
    private const string ListColumns = """
        SELECT a.id AS Id, a.room_id AS RoomId, r.code AS RoomCode, r.name AS RoomName,
               r.location_id AS LocationId, l.name AS LocationName, l.time_zone AS TimeZone,
               a.family AS Family, a.severity AS Severity, a.state AS State, a.rule_code AS RuleCode,
               a.summary AS Summary, a.raised_at_utc AS RaisedAtUtc, a.last_seen_at_utc AS LastSeenAtUtc,
               a.updated_at_utc AS UpdatedAtUtc, a.occurrence_count AS OccurrenceCount,
               a.consecutive_clear_checks AS ConsecutiveClearChecks, a.forecast_only AS IsForecast,
               a.expected_at_utc AS ExpectedAtUtc, a.resolved_at_utc AS ResolvedAtUtc,
               a.resolution_reason AS ResolutionReason, a.row_version AS Version
        FROM alerts a
        JOIN rooms r ON r.id = a.room_id
        JOIN locations l ON l.id = r.location_id
        """;

    // Every filter is optional with ONE fixed SQL text. Lists use a flag (@AnyX) because an empty IN () is invalid.
    private const string SearchWhere = """

        WHERE (@AnyState = FALSE OR a.state IN @States)
          AND (@AnySeverity = FALSE OR a.severity IN @Severities)
          AND (@AnyFamily = FALSE OR a.family IN @Families)
          AND (@LocationId IS NULL OR r.location_id = @LocationId)
          AND (@RoomId IS NULL OR a.room_id = @RoomId)
          AND (@RaisedFromUtc IS NULL OR a.raised_at_utc >= @RaisedFromUtc)
          AND (@RaisedToUtc IS NULL OR a.raised_at_utc < @RaisedToUtc)
          AND (@ChangedSinceUtc IS NULL OR a.updated_at_utc > @ChangedSinceUtc)
          AND (@Search IS NULL OR r.code LIKE CONCAT('%', @Search, '%')
                               OR r.name LIKE CONCAT('%', @Search, '%')
                               OR a.summary LIKE CONCAT('%', @Search, '%'))
        """;

    // The ORDER BY comes from this fixed list, never from client text (no SQL injection possible).
    private static readonly Dictionary<AlertSort, string> OrderBy = new()
    {
        [AlertSort.RaisedDesc] = "ORDER BY a.raised_at_utc DESC, a.id DESC",
        [AlertSort.SeverityDesc] = "ORDER BY (a.severity = 'Critical') DESC, a.raised_at_utc DESC, a.id DESC"
    };

    private const string CountSql = """
        SELECT COUNT(*)
        FROM alerts a
        JOIN rooms r ON r.id = a.room_id
        """;

    private const string InsertAlertSql = """
        INSERT INTO alerts
            (room_id, family, severity, state, rule_code, summary, raised_at_utc, last_seen_at_utc, updated_at_utc,
             occurrence_count, consecutive_clear_checks, forecast_only, expected_at_utc, first_reading_id,
             latest_reading_id, snapshot_json, raised_by_evaluation_run_id)
        VALUES
            (@RoomId, @Family, @Severity, @State, @RuleCode, @Summary, @RaisedAtUtc, @LastSeenAtUtc, @UpdatedAtUtc,
             @OccurrenceCount, 0, @ForecastOnly, @ExpectedAtUtc, @FirstReadingId,
             @LatestReadingId, @SnapshotJson, @RaisedByEvaluationRunId);
        SELECT LAST_INSERT_ID();
        """;

    private const string InsertEventSql = """
        INSERT INTO alert_events
            (alert_id, event_type, at_utc, user_id, from_severity, to_severity, note, evaluation_run_id)
        VALUES
            (@AlertId, @EventType, @AtUtc, @UserId, @FromSeverity, @ToSeverity, @Note, @EvaluationRunId);
        """;

    private const string RepeatSql = """
        UPDATE alerts
        SET occurrence_count = occurrence_count + 1,
            last_seen_at_utc = @Now,
            updated_at_utc = @Now,
            latest_reading_id = COALESCE(@ReadingId, latest_reading_id),
            consecutive_clear_checks = 0,
            forecast_only = forecast_only AND NOT @FromObservation
        WHERE id = @Id AND state <> 'Resolved';
        """;

    private const string EscalateSql = """
        UPDATE alerts
        SET severity = @Severity,
            state = 'Open',
            occurrence_count = occurrence_count + 1,
            last_seen_at_utc = @Now,
            updated_at_utc = @Now,
            latest_reading_id = COALESCE(@ReadingId, latest_reading_id),
            consecutive_clear_checks = 0,
            forecast_only = forecast_only AND NOT @FromObservation,
            row_version = row_version + 1
        WHERE id = @Id AND state <> 'Resolved';
        """;

    private const string ClearCheckSql = """
        UPDATE alerts
        SET consecutive_clear_checks = consecutive_clear_checks + 1, updated_at_utc = @Now
        WHERE id = @Id AND state <> 'Resolved';
        """;

    private const string AutoResolveSql = """
        UPDATE alerts
        SET state = 'Resolved', resolved_at_utc = @Now, resolution_reason = @Reason,
            consecutive_clear_checks = consecutive_clear_checks + 1,
            updated_at_utc = @Now, row_version = row_version + 1
        WHERE id = @Id AND state <> 'Resolved';
        """;

    private const string LockForActionSql = """
        SELECT state AS State, row_version AS RowVersion FROM alerts WHERE id = @Id FOR UPDATE;
        """;

    private const string AcknowledgeSql = """
        UPDATE alerts SET state = 'Acknowledged', updated_at_utc = @Now, row_version = row_version + 1
        WHERE id = @Id;
        """;

    private const string ResolveSql = """
        UPDATE alerts
        SET state = 'Resolved', resolved_at_utc = @Now, resolved_by_user_id = @UserId, resolution_reason = 'Manual',
            updated_at_utc = @Now, row_version = row_version + 1
        WHERE id = @Id;
        """;

    private const string EventsSql = """
        SELECT e.id AS Id, e.event_type AS Type, e.at_utc AS AtUtc, e.user_id AS UserId, u.display_name AS ActorName,
               e.from_severity AS FromSeverity, e.to_severity AS ToSeverity, e.note AS Note,
               e.evaluation_run_id AS EvaluationRunId
        FROM alert_events e
        LEFT JOIN users u ON u.id = e.user_id
        WHERE e.alert_id = @AlertId
        ORDER BY e.at_utc, e.id;
        """;

    private const string SummarySql = """
        SELECT CAST(COALESCE(SUM(state = 'Open' AND severity = 'Critical'), 0) AS SIGNED) AS CriticalOpen,
               CAST(COALESCE(SUM(state = 'Open' AND severity = 'Warning'), 0) AS SIGNED) AS WarningOpen,
               CAST(COALESCE(SUM(state = 'Acknowledged'), 0) AS SIGNED) AS Acknowledged
        FROM alerts WHERE state <> 'Resolved';
        SELECT family AS Family, COUNT(*) AS Count
        FROM alerts WHERE state <> 'Resolved'
        GROUP BY family ORDER BY family;
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public AlertRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // ---------------- rule engine ----------------

    public async Task<IReadOnlyList<Alert>> GetUnresolvedAsync(CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<Alert>(
            new CommandDefinition(EntityColumns + "\nWHERE state <> 'Resolved';", cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<long> RaiseAsync(Alert alert, AlertEvent raisedEvent, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(InsertAlertSql, new
        {
            alert.RoomId,
            Family = alert.Family.ToString(),
            Severity = alert.Severity.ToString(),
            State = alert.State.ToString(),
            alert.RuleCode,
            alert.Summary,
            alert.RaisedAtUtc,
            alert.LastSeenAtUtc,
            alert.UpdatedAtUtc,
            alert.OccurrenceCount,
            alert.ForecastOnly,
            alert.ExpectedAtUtc,
            alert.FirstReadingId,
            alert.LatestReadingId,
            alert.SnapshotJson,
            alert.RaisedByEvaluationRunId
        }, tx, cancellationToken: ct));

        raisedEvent.AlertId = id;
        await InsertEventAsync(connection, tx, raisedEvent, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task RepeatAsync(long alertId, long? latestReadingId, bool fromObservation, DateTime nowUtc,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(RepeatSql,
            new { Id = alertId, ReadingId = latestReadingId, FromObservation = fromObservation, Now = nowUtc },
            cancellationToken: ct));
    }

    public async Task EscalateAsync(long alertId, AlertSeverity newSeverity, long? latestReadingId,
        bool fromObservation, AlertEvent escalatedEvent, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        var changed = await connection.ExecuteAsync(new CommandDefinition(EscalateSql, new
        {
            Id = alertId,
            Severity = newSeverity.ToString(),
            ReadingId = latestReadingId,
            FromObservation = fromObservation,
            Now = escalatedEvent.AtUtc
        }, tx, cancellationToken: ct));

        if (changed == 1)
        {
            await InsertEventAsync(connection, tx, escalatedEvent, ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task AddClearCheckAsync(long alertId, DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(ClearCheckSql, new { Id = alertId, Now = nowUtc },
            cancellationToken: ct));
    }

    public async Task<bool> AutoResolveAsync(long alertId, ResolutionReason reason, AlertEvent resolvedEvent,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        var changed = await connection.ExecuteAsync(new CommandDefinition(AutoResolveSql,
            new { Id = alertId, Reason = reason.ToString(), Now = resolvedEvent.AtUtc }, tx, cancellationToken: ct));
        if (changed == 1)
        {
            await InsertEventAsync(connection, tx, resolvedEvent, ct);
        }
        await tx.CommitAsync(ct);
        return changed == 1;
    }

    // ---------------- API ----------------

    public async Task<(IReadOnlyList<AlertListItem> Items, long Total)> SearchAsync(AlertQuery query,
        CancellationToken ct)
    {
        var sql = ListColumns + SearchWhere + "\n" + OrderBy[query.Sort] + "\nLIMIT @PageSize OFFSET @Offset;\n" +
                  CountSql + SearchWhere + ";";

        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var results = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            AnyState = query.State.Count > 0,
            States = Names(query.State),
            AnySeverity = query.Severity.Count > 0,
            Severities = Names(query.Severity),
            AnyFamily = query.Family.Count > 0,
            Families = Names(query.Family),
            query.LocationId,
            query.RoomId,
            query.RaisedFromUtc,
            query.RaisedToUtc,
            query.ChangedSinceUtc,
            query.Search,
            query.PageSize,
            Offset = query.GetOffset()
        }, cancellationToken: ct));

        var items = (await results.ReadAsync<ListRow>()).Select(r => r.ToItem()).ToList();
        var total = await results.ReadSingleAsync<long>();
        return (items, total);
    }

    public async Task<AlertListItem?> GetListItemAsync(long id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<ListRow>(
            new CommandDefinition(ListColumns + "\nWHERE a.id = @Id;", new { Id = id }, cancellationToken: ct));
        return row?.ToItem();
    }

    public async Task<Alert?> GetByIdAsync(long id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<Alert>(
            new CommandDefinition(EntityColumns + "\nWHERE id = @Id;", new { Id = id }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<AlertEventResponse>> GetEventsAsync(long alertId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<EventRow>(
            new CommandDefinition(EventsSql, new { AlertId = alertId }, cancellationToken: ct));
        return rows.Select(r => new AlertEventResponse(r.Id, r.Type, r.AtUtc, r.UserId, r.ActorName, r.FromSeverity,
            r.ToSeverity, r.Note, r.EvaluationRunId)).ToList();
    }

    public async Task<AlertSummaryResponse> GetSummaryAsync(DateTime serverTimeUtc, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var results = await connection.QueryMultipleAsync(
            new CommandDefinition(SummarySql, cancellationToken: ct));
        var totals = await results.ReadSingleAsync<SummaryRow>();
        var families = (await results.ReadAsync<FamilyRow>())
            .Select(f => new FamilyCount(f.Family, (int)f.Count)).ToList();
        return new AlertSummaryResponse((int)totals.CriticalOpen, (int)totals.WarningOpen, (int)totals.Acknowledged,
            families, serverTimeUtc);
    }

    public Task<AlertActionOutcome> AcknowledgeAsync(long alertId, int userId, string? note, int? expectedVersion,
        DateTime nowUtc, CancellationToken ct) =>
        UserActionAsync(alertId, expectedVersion, AcknowledgeSql, new AlertEvent
        {
            AlertId = alertId, EventType = AlertEventType.Acknowledged, AtUtc = nowUtc, UserId = userId, Note = note
        }, ct);

    public Task<AlertActionOutcome> ResolveAsync(long alertId, int userId, string note, int? expectedVersion,
        DateTime nowUtc, CancellationToken ct) =>
        UserActionAsync(alertId, expectedVersion, ResolveSql, new AlertEvent
        {
            AlertId = alertId, EventType = AlertEventType.Resolved, AtUtc = nowUtc, UserId = userId, Note = note
        }, ct);

    /// <summary>
    /// Acknowledge / resolve in ONE transaction: lock the row (SELECT ... FOR UPDATE), check state and version,
    /// update, write the event. Two managers clicking "Resolve" at the same moment: the second one waits for the
    /// lock, then sees "Resolved" and gets AlreadyResolved (409).
    /// </summary>
    private async Task<AlertActionOutcome> UserActionAsync(long alertId, int? expectedVersion, string updateSql,
        AlertEvent evt, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        var current = await connection.QuerySingleOrDefaultAsync<LockRow>(
            new CommandDefinition(LockForActionSql, new { Id = alertId }, tx, cancellationToken: ct));
        if (current is null) return AlertActionOutcome.NotFound;
        if (current.State == AlertState.Resolved) return AlertActionOutcome.AlreadyResolved;
        if (expectedVersion is not null && expectedVersion != current.RowVersion)
            return AlertActionOutcome.VersionMismatch;

        await connection.ExecuteAsync(new CommandDefinition(updateSql,
            new { Id = alertId, Now = evt.AtUtc, evt.UserId }, tx, cancellationToken: ct));
        await InsertEventAsync(connection, tx, evt, ct);
        await tx.CommitAsync(ct);
        return AlertActionOutcome.Done;
    }

    private static Task InsertEventAsync(MySqlConnection connection, MySqlTransaction tx, AlertEvent e,
        CancellationToken ct) =>
        connection.ExecuteAsync(new CommandDefinition(InsertEventSql, new
        {
            e.AlertId,
            EventType = e.EventType.ToString(),
            e.AtUtc,
            e.UserId,
            FromSeverity = e.FromSeverity?.ToString(),
            ToSeverity = e.ToSeverity?.ToString(),
            e.Note,
            e.EvaluationRunId
        }, tx, cancellationToken: ct));

    private static string[] Names<T>(List<T> values) where T : struct, Enum =>
        // A dummy value keeps "IN @List" valid when the list is empty (the @AnyX flag then ignores it).
        values.Count == 0 ? ["-"] : values.Select(v => v.ToString()).ToArray();

    // Row classes with settable properties: Dapper converts the MySQL types (e.g. BIGINT UNSIGNED) for us.
    private sealed class ListRow
    {
        public long Id { get; set; }
        public int RoomId { get; set; }
        public string RoomCode { get; set; } = "";
        public string RoomName { get; set; } = "";
        public int LocationId { get; set; }
        public string LocationName { get; set; } = "";
        public string TimeZone { get; set; } = "";
        public ConditionFamily Family { get; set; }
        public AlertSeverity Severity { get; set; }
        public AlertState State { get; set; }
        public string RuleCode { get; set; } = "";
        public string Summary { get; set; } = "";
        public DateTime RaisedAtUtc { get; set; }
        public DateTime LastSeenAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
        public int OccurrenceCount { get; set; }
        public int ConsecutiveClearChecks { get; set; }
        public bool IsForecast { get; set; }
        public DateTime? ExpectedAtUtc { get; set; }
        public DateTime? ResolvedAtUtc { get; set; }
        public ResolutionReason? ResolutionReason { get; set; }
        public int Version { get; set; }

        public AlertListItem ToItem() => new(Id, RoomId, RoomCode, RoomName, LocationId, LocationName, TimeZone, Family,
            Severity, State, RuleCode, Summary, RaisedAtUtc, LastSeenAtUtc, UpdatedAtUtc, OccurrenceCount,
            ConsecutiveClearChecks, IsForecast, ExpectedAtUtc, ResolvedAtUtc, ResolutionReason, Version);
    }

    private sealed class EventRow
    {
        public long Id { get; set; }
        public AlertEventType Type { get; set; }
        public DateTime AtUtc { get; set; }
        public int? UserId { get; set; }
        public string? ActorName { get; set; }
        public AlertSeverity? FromSeverity { get; set; }
        public AlertSeverity? ToSeverity { get; set; }
        public string? Note { get; set; }
        public long? EvaluationRunId { get; set; }
    }

    private sealed class LockRow
    {
        public AlertState State { get; set; }
        public int RowVersion { get; set; }
    }

    private sealed class SummaryRow
    {
        public long CriticalOpen { get; set; }
        public long WarningOpen { get; set; }
        public long Acknowledged { get; set; }
    }

    private sealed class FamilyRow
    {
        public ConditionFamily Family { get; set; }
        public long Count { get; set; }
    }
}
