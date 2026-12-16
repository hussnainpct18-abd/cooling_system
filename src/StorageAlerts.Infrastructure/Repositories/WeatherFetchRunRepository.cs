using Dapper;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IWeatherFetchRunRepository"/>.</summary>
public sealed class WeatherFetchRunRepository : IWeatherFetchRunRepository
{
    private const string RunColumns = """
        SELECT id, trigger_type, started_at_utc, finished_at_utc, status, locations_total,
               locations_succeeded, locations_failed, readings_stored, error_summary
        FROM weather_fetch_runs
        """;

    private const string InsertRunSql = """
        INSERT INTO weather_fetch_runs
            (trigger_type, started_at_utc, finished_at_utc, status, locations_total,
             locations_succeeded, locations_failed, readings_stored, error_summary)
        VALUES
            (@TriggerType, @StartedAtUtc, @FinishedAtUtc, @Status, @LocationsTotal,
             @LocationsSucceeded, @LocationsFailed, @ReadingsStored, @ErrorSummary);
        SELECT LAST_INSERT_ID();
        """;

    private const string CompleteRunSql = """
        UPDATE weather_fetch_runs
        SET finished_at_utc = @FinishedAtUtc,
            status = @Status,
            locations_total = @LocationsTotal,
            locations_succeeded = @LocationsSucceeded,
            locations_failed = @LocationsFailed,
            readings_stored = @ReadingsStored,
            error_summary = @ErrorSummary
        WHERE id = @Id;
        """;

    private const string InsertAttemptSql = """
        INSERT INTO weather_fetch_attempts
            (run_id, location_id, succeeded, http_status, duration_ms, readings_stored, error_message, created_at_utc)
        VALUES
            (@RunId, @LocationId, @Succeeded, @HttpStatus, @DurationMs, @ReadingsStored, @ErrorMessage, @CreatedAtUtc);
        """;

    private const string RunsPageSql = RunColumns + """

        ORDER BY started_at_utc DESC, id DESC
        LIMIT @PageSize OFFSET @Offset;
        SELECT COUNT(*) FROM weather_fetch_runs;
        """;

    private const string RunByIdSql = RunColumns + """

        WHERE id = @Id;
        """;

    private const string AttemptsForRunSql = """
        SELECT id, run_id, location_id, succeeded, http_status, duration_ms, readings_stored,
               error_message, created_at_utc
        FROM weather_fetch_attempts
        WHERE run_id = @RunId
        ORDER BY id;
        """;

    private const string LastSuccessfulFetchSql = """
        SELECT MAX(created_at_utc)
        FROM weather_fetch_attempts
        WHERE location_id = @LocationId AND succeeded = TRUE;
        """;

    private const string StaleLocationsSql = """
        SELECT l.name
        FROM locations l
        WHERE l.is_active = TRUE
          AND NOT EXISTS (SELECT 1 FROM weather_fetch_attempts a
                          WHERE a.location_id = l.id
                            AND a.succeeded = TRUE
                            AND a.created_at_utc >= @CutoffUtc)
        ORDER BY l.name;
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public WeatherFetchRunRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<long> CreateRunAsync(WeatherFetchRun run, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<long>(
            new CommandDefinition(InsertRunSql, ToParameters(run), cancellationToken: ct));
    }

    public async Task CompleteRunAsync(WeatherFetchRun run, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(CompleteRunSql, ToParameters(run), cancellationToken: ct));
    }

    public async Task AddAttemptAsync(WeatherFetchAttempt attempt, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(InsertAttemptSql, attempt, cancellationToken: ct));
    }

    public async Task<PagedResult<WeatherFetchRun>> GetRunsAsync(PagedQuery query, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var results = await connection.QueryMultipleAsync(
            new CommandDefinition(RunsPageSql, new { query.PageSize, Offset = query.GetOffset() }, cancellationToken: ct));
        var items = (await results.ReadAsync<WeatherFetchRun>()).ToList();
        var total = await results.ReadSingleAsync<long>();
        return new PagedResult<WeatherFetchRun>(items, query.Page, query.PageSize, total);
    }

    public async Task<WeatherFetchRun?> GetRunByIdAsync(long id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<WeatherFetchRun>(
            new CommandDefinition(RunByIdSql, new { Id = id }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<WeatherFetchAttempt>> GetAttemptsForRunAsync(long runId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<WeatherFetchAttempt>(
            new CommandDefinition(AttemptsForRunSql, new { RunId = runId }, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<DateTime?> GetLastSuccessfulFetchAsync(int locationId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<DateTime?>(
            new CommandDefinition(LastSuccessfulFetchSql, new { LocationId = locationId }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<string>> GetStaleLocationNamesAsync(DateTime cutoffUtc, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var names = await connection.QueryAsync<string>(
            new CommandDefinition(StaleLocationsSql, new { CutoffUtc = cutoffUtc }, cancellationToken: ct));
        return names.ToList();
    }

    /// <summary>Enums as text, to match the MySQL ENUM('Scheduled', ...) columns.</summary>
    private static object ToParameters(WeatherFetchRun run) => new
    {
        run.Id,
        TriggerType = run.TriggerType.ToString(),
        run.StartedAtUtc,
        run.FinishedAtUtc,
        Status = run.Status.ToString(),
        run.LocationsTotal,
        run.LocationsSucceeded,
        run.LocationsFailed,
        run.ReadingsStored,
        run.ErrorSummary
    };
}
