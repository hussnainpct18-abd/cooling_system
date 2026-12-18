using Dapper;
using MySqlConnector;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IRoomRequirementRepository"/>. Rows are only ever inserted.</summary>
public sealed class RoomRequirementRepository : IRoomRequirementRepository
{
    internal const string InsertSql = """
        INSERT INTO room_requirements (room_id, effective_from_utc, min_temp_c, max_temp_c, min_humidity_pct,
                                       max_humidity_pct, created_by_user_id, created_at_utc)
        VALUES (@RoomId, @EffectiveFromUtc, @MinTempC, @MaxTempC, @MinHumidityPct, @MaxHumidityPct,
                @CreatedByUserId, @CreatedAtUtc);
        SELECT LAST_INSERT_ID();
        """;

    private const string Columns = """
        SELECT q.id, q.room_id, q.effective_from_utc, q.min_temp_c, q.max_temp_c, q.min_humidity_pct,
               q.max_humidity_pct, q.created_by_user_id, q.created_at_utc, u.display_name AS created_by_name
        FROM room_requirements q
        LEFT JOIN users u ON u.id = q.created_by_user_id
        """;

    private const string HistorySql = Columns + """

        WHERE q.room_id = @RoomId
        ORDER BY q.effective_from_utc DESC, q.id DESC;
        """;

    private const string CurrentSql = Columns + """

        WHERE q.room_id = @RoomId AND q.effective_from_utc <= @At
        ORDER BY q.effective_from_utc DESC, q.id DESC
        LIMIT 1;
        """;

    // The current row of every room: the row whose start is the latest start that is not in the future.
    private const string CurrentForAllSql = Columns + """

        WHERE q.effective_from_utc = (
            SELECT MAX(q2.effective_from_utc) FROM room_requirements q2
            WHERE q2.room_id = q.room_id AND q2.effective_from_utc <= @At);
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public RoomRequirementRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<RequirementRecord>> GetHistoryAsync(int roomId, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<Row>(
            new CommandDefinition(HistorySql, new { RoomId = roomId }, cancellationToken: ct));
        return rows.Select(r => r.ToRecord()).ToList();
    }

    public async Task<RequirementRecord?> GetCurrentAsync(int roomId, DateTime atUtc, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(
            new CommandDefinition(CurrentSql, new { RoomId = roomId, At = atUtc }, cancellationToken: ct));
        return row?.ToRecord();
    }

    public async Task<IReadOnlyDictionary<int, RoomRequirement>> GetCurrentForAllAsync(DateTime atUtc,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<Row>(
            new CommandDefinition(CurrentForAllSql, new { At = atUtc }, cancellationToken: ct));
        // (room_id, effective_from_utc) is UNIQUE, so there is one row per room.
        return rows.ToDictionary(r => r.RoomId, r => r.ToRecord().Requirement);
    }

    public async Task<int> AddAsync(RoomRequirement requirement, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        try
        {
            return await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(InsertSql, requirement, cancellationToken: ct));
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new DuplicateEntityException("A requirement with the same start already exists.", ex);
        }
    }

    private sealed class Row
    {
        public int Id { get; set; }
        public int RoomId { get; set; }
        public DateTime EffectiveFromUtc { get; set; }
        public decimal MinTempC { get; set; }
        public decimal MaxTempC { get; set; }
        public decimal MinHumidityPct { get; set; }
        public decimal MaxHumidityPct { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string? CreatedByName { get; set; }

        public RequirementRecord ToRecord() => new(new RoomRequirement
        {
            Id = Id,
            RoomId = RoomId,
            EffectiveFromUtc = EffectiveFromUtc,
            MinTempC = MinTempC,
            MaxTempC = MaxTempC,
            MinHumidityPct = MinHumidityPct,
            MaxHumidityPct = MaxHumidityPct,
            CreatedByUserId = CreatedByUserId,
            CreatedAtUtc = CreatedAtUtc
        }, CreatedByName);
    }
}
