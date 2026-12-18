using Dapper;
using MySqlConnector;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>Dapper implementation of <see cref="IRoomRepository"/>. Enums are written as text (MySQL ENUM).</summary>
public sealed class RoomRepository : IRoomRepository
{
    private const string RoomColumns = """
        r.id, r.location_id, r.code, r.name, r.status, r.cooling_capacity_c, r.heating_capacity_c,
        r.dehumidify_capacity_pct, r.storage_capacity, r.capacity_unit, r.is_active, r.created_at_utc, r.updated_at_utc
        """;

    // One row per room with its city and its unresolved alert counts (a sub-query per count keeps it readable).
    private const string RecordSelect = "SELECT " + RoomColumns + """
        ,
               l.name AS location_name, l.time_zone,
               (SELECT COUNT(*) FROM alerts a WHERE a.room_id = r.id AND a.state <> 'Resolved' AND a.severity = 'Critical') AS open_critical,
               (SELECT COUNT(*) FROM alerts a WHERE a.room_id = r.id AND a.state <> 'Resolved' AND a.severity = 'Warning') AS open_warning
        FROM rooms r
        JOIN locations l ON l.id = r.location_id
        """;

    private const string SearchWhere = """

        WHERE (@IncludeInactive OR r.is_active = TRUE)
          AND (@LocationId IS NULL OR r.location_id = @LocationId)
          AND (@Status IS NULL OR r.status = @Status)
          AND (@Search IS NULL OR r.code LIKE CONCAT('%', @Search, '%') OR r.name LIKE CONCAT('%', @Search, '%'))
          AND (@AnyIds = FALSE OR r.id IN @Ids)
        ORDER BY r.code;
        """;

    private const string EvaluableSql = "SELECT " + RoomColumns + """

        FROM rooms r
        JOIN locations l ON l.id = r.location_id
        WHERE r.is_active = TRUE AND r.status = 'Active' AND l.is_active = TRUE
        ORDER BY r.code;
        """;

    private const string ByCodeSql = "SELECT " + RoomColumns + "\nFROM rooms r WHERE r.code = @Code;";

    private const string InsertRoomSql = """
        INSERT INTO rooms (location_id, code, name, status, cooling_capacity_c, heating_capacity_c,
                           dehumidify_capacity_pct, storage_capacity, capacity_unit, is_active, created_at_utc)
        VALUES (@LocationId, @Code, @Name, @Status, @CoolingCapacityC, @HeatingCapacityC,
                @DehumidifyCapacityPct, @StorageCapacity, @CapacityUnit, @IsActive, @CreatedAtUtc);
        SELECT LAST_INSERT_ID();
        """;

    private const string UpdateSql = """
        UPDATE rooms
        SET location_id = @LocationId, code = @Code, name = @Name, cooling_capacity_c = @CoolingCapacityC,
            heating_capacity_c = @HeatingCapacityC, dehumidify_capacity_pct = @DehumidifyCapacityPct,
            storage_capacity = @StorageCapacity, capacity_unit = @CapacityUnit, updated_at_utc = @UpdatedAtUtc
        WHERE id = @Id AND is_active = TRUE;
        """;

    private const string StatusSql = """
        UPDATE rooms SET status = @Status, is_active = @IsActive, updated_at_utc = @Now WHERE id = @RoomId;
        """;

    // Events first (they need the alerts that are still unresolved), then the alerts themselves.
    private const string ResolveRoomAlertsSql = """
        INSERT INTO alert_events (alert_id, event_type, at_utc, user_id, note)
        SELECT id, 'Resolved', @Now, @UserId, @Note FROM alerts WHERE room_id = @RoomId AND state <> 'Resolved';
        UPDATE alerts
        SET state = 'Resolved', resolved_at_utc = @Now, resolved_by_user_id = @UserId,
            resolution_reason = 'RoomNotOperational', updated_at_utc = @Now, row_version = row_version + 1
        WHERE room_id = @RoomId AND state <> 'Resolved';
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public RoomRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<Room>> GetEvaluableAsync(CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return (await connection.QueryAsync<Room>(new CommandDefinition(EvaluableSql, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<RoomRecord>> SearchAsync(RoomQuery query, IReadOnlyCollection<int>? onlyIds,
        CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<RecordRow>(new CommandDefinition(RecordSelect + SearchWhere, new
        {
            query.IncludeInactive,
            query.LocationId,
            Status = query.Status?.ToString(),
            Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            // "IN ()" is invalid SQL, so an empty list becomes a dummy id that matches nothing.
            AnyIds = onlyIds is not null,
            Ids = onlyIds is { Count: > 0 } ? onlyIds : [-1]
        }, cancellationToken: ct));
        return rows.Select(r => r.ToRecord()).ToList();
    }

    public async Task<RoomRecord?> GetAsync(int id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<RecordRow>(
            new CommandDefinition(RecordSelect + "\nWHERE r.id = @Id;", new { Id = id }, cancellationToken: ct));
        return row?.ToRecord();
    }

    public async Task<Room?> GetByCodeAsync(string code, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<Room>(
            new CommandDefinition(ByCodeSql, new { Code = code }, cancellationToken: ct));
    }

    public async Task<int> CreateAsync(Room room, RoomRequirement firstRequirement, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        try
        {
            var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(InsertRoomSql,
                Parameters(room), tx, cancellationToken: ct));
            firstRequirement.RoomId = id;
            await connection.ExecuteAsync(new CommandDefinition(RoomRequirementRepository.InsertSql,
                firstRequirement, tx, cancellationToken: ct));
            await tx.CommitAsync(ct);
            return id;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new DuplicateEntityException("Room code already exists.", ex);
        }
    }

    public async Task<bool> UpdateAsync(Room room, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        try
        {
            return await connection.ExecuteAsync(new CommandDefinition(UpdateSql, Parameters(room),
                cancellationToken: ct)) > 0;
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            throw new DuplicateEntityException("Room code already exists.", ex);
        }
    }

    public async Task<int> ChangeStatusAsync(int roomId, RoomStatus status, bool isActive, int userId, string note,
        DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition(StatusSql,
            new { RoomId = roomId, Status = status.ToString(), IsActive = isActive, Now = nowUtc }, tx,
            cancellationToken: ct));

        var resolved = 0;
        if (status != RoomStatus.Active || !isActive)
        {
            // Both statements touch one row per open alert (an event, then the alert): the total / 2 = alerts resolved.
            resolved = await connection.ExecuteAsync(new CommandDefinition(ResolveRoomAlertsSql,
                new { RoomId = roomId, UserId = userId, Note = note, Now = nowUtc }, tx, cancellationToken: ct)) / 2;
        }

        await tx.CommitAsync(ct);
        return resolved;
    }

    private static object Parameters(Room r) => new
    {
        r.Id,
        r.LocationId,
        r.Code,
        r.Name,
        Status = r.Status.ToString(),
        r.CoolingCapacityC,
        r.HeatingCapacityC,
        r.DehumidifyCapacityPct,
        r.StorageCapacity,
        r.CapacityUnit,
        r.IsActive,
        r.CreatedAtUtc,
        r.UpdatedAtUtc
    };

    /// <summary>Flat SQL row (room + city + counts); settable properties so Dapper converts the number types.</summary>
    private sealed class RecordRow
    {
        public int Id { get; set; }
        public int LocationId { get; set; }
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public RoomStatus Status { get; set; }
        public decimal CoolingCapacityC { get; set; }
        public decimal HeatingCapacityC { get; set; }
        public decimal DehumidifyCapacityPct { get; set; }
        public decimal? StorageCapacity { get; set; }
        public string? CapacityUnit { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
        public string LocationName { get; set; } = "";
        public string TimeZone { get; set; } = "";
        public long OpenCritical { get; set; }
        public long OpenWarning { get; set; }

        public RoomRecord ToRecord() => new(new Room
        {
            Id = Id,
            LocationId = LocationId,
            Code = Code,
            Name = Name,
            Status = Status,
            CoolingCapacityC = CoolingCapacityC,
            HeatingCapacityC = HeatingCapacityC,
            DehumidifyCapacityPct = DehumidifyCapacityPct,
            StorageCapacity = StorageCapacity,
            CapacityUnit = CapacityUnit,
            IsActive = IsActive,
            CreatedAtUtc = CreatedAtUtc,
            UpdatedAtUtc = UpdatedAtUtc
        }, LocationName, TimeZone, (int)OpenCritical, (int)OpenWarning);
    }
}
