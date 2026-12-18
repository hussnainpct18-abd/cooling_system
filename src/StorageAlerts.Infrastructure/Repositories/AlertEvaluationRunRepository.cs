using Dapper;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IAlertEvaluationRunRepository"/>.</summary>
public sealed class AlertEvaluationRunRepository : IAlertEvaluationRunRepository
{
    private const string InsertSql = """
        INSERT INTO alert_evaluation_runs
            (trigger_type, fetch_run_id, started_at_utc, finished_at_utc, status, rooms_evaluated,
             alerts_raised, alerts_escalated, alerts_repeated, alerts_resolved, error_summary)
        VALUES
            (@TriggerType, @FetchRunId, @StartedAtUtc, @FinishedAtUtc, @Status, @RoomsEvaluated,
             @AlertsRaised, @AlertsEscalated, @AlertsRepeated, @AlertsResolved, @ErrorSummary);
        SELECT LAST_INSERT_ID();
        """;

    private const string CompleteSql = """
        UPDATE alert_evaluation_runs
        SET finished_at_utc = @FinishedAtUtc, status = @Status, rooms_evaluated = @RoomsEvaluated,
            alerts_raised = @AlertsRaised, alerts_escalated = @AlertsEscalated,
            alerts_repeated = @AlertsRepeated, alerts_resolved = @AlertsResolved, error_summary = @ErrorSummary
        WHERE id = @Id;
        """;

    private const string Where = """

        WHERE (@FetchRunId IS NULL OR fetch_run_id = @FetchRunId)
        """;

    private const string PageSql = """
        SELECT id, trigger_type, fetch_run_id, started_at_utc, finished_at_utc, status, rooms_evaluated,
               alerts_raised, alerts_escalated, alerts_repeated, alerts_resolved, error_summary
        FROM alert_evaluation_runs
        """ + Where + """

        ORDER BY started_at_utc DESC, id DESC
        LIMIT @PageSize OFFSET @Offset;
        SELECT COUNT(*) FROM alert_evaluation_runs
        """ + Where + ";";

    private readonly IDbConnectionFactory _connectionFactory;

    public AlertEvaluationRunRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<long> CreateAsync(AlertEvaluationRun run, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<long>(
            new CommandDefinition(InsertSql, ToParameters(run), cancellationToken: ct));
    }

    public async Task CompleteAsync(AlertEvaluationRun run, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(CompleteSql, ToParameters(run), cancellationToken: ct));
    }

    public async Task<PagedResult<AlertEvaluationRun>> GetPageAsync(EvaluationRunQuery query, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var results = await connection.QueryMultipleAsync(new CommandDefinition(PageSql,
            new { query.FetchRunId, query.PageSize, Offset = query.GetOffset() }, cancellationToken: ct));
        var items = (await results.ReadAsync<AlertEvaluationRun>()).ToList();
        var total = await results.ReadSingleAsync<long>();
        return new PagedResult<AlertEvaluationRun>(items, query.Page, query.PageSize, total);
    }

    private static object ToParameters(AlertEvaluationRun r) => new
    {
        r.Id,
        TriggerType = r.TriggerType.ToString(),
        r.FetchRunId,
        r.StartedAtUtc,
        r.FinishedAtUtc,
        Status = r.Status.ToString(),
        r.RoomsEvaluated,
        r.AlertsRaised,
        r.AlertsEscalated,
        r.AlertsRepeated,
        r.AlertsResolved,
        r.ErrorSummary
    };
}
