using Dapper;
using StorageAlerts.Application.Stock;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Infrastructure.Repositories;

/// <summary>
/// Dapper implementation of <see cref="IStockRepository"/>. Stock is never stored: every query derives it
/// from stock_movements with SUM(CASE In THEN +q ELSE -q).
/// </summary>
public sealed class StockRepository : IStockRepository
{
    private const string StockSql = """
        SELECT m.room_id, r.code AS room_code, r.name AS room_name, m.product_id, p.name AS product_name, p.unit,
               SUM(CASE WHEN m.direction = 'In' THEN m.quantity ELSE -m.quantity END) AS quantity,
               p.min_temp_c, p.max_temp_c, p.min_humidity_pct, p.max_humidity_pct,
               MAX(m.occurred_at_utc) AS last_movement_at_utc
        FROM stock_movements m
        JOIN products p ON p.id = m.product_id
        JOIN rooms r ON r.id = m.room_id
        WHERE m.occurred_at_utc <= @AsOf AND (@RoomId IS NULL OR m.room_id = @RoomId)
        GROUP BY m.room_id, r.code, r.name, m.product_id, p.name, p.unit,
                 p.min_temp_c, p.max_temp_c, p.min_humidity_pct, p.max_humidity_pct
        HAVING quantity > 0
        ORDER BY r.code, p.name;
        """;

    private const string MovementColumns = """
        SELECT m.id, m.room_id, m.product_id, m.direction, m.quantity, m.reference, m.occurred_at_utc,
               m.recorded_by_user_id, p.name AS product_name, p.unit, u.display_name AS recorded_by_name
        FROM stock_movements m
        JOIN products p ON p.id = m.product_id
        JOIN users u ON u.id = m.recorded_by_user_id
        """;

    private const string MovementWhere = """

        WHERE m.room_id = @RoomId
          AND (@ProductId IS NULL OR m.product_id = @ProductId)
          AND (@Direction IS NULL OR m.direction = @Direction)
          AND (@FromUtc IS NULL OR m.occurred_at_utc >= @FromUtc)
          AND (@ToUtc IS NULL OR m.occurred_at_utc < @ToUtc)
        """;

    // FOR UPDATE on the room row: a second movement for the same room waits here until we commit.
    private const string LockRoomSql = "SELECT id FROM rooms WHERE id = @RoomId FOR UPDATE;";

    private const string ProductStockSql = """
        SELECT COALESCE(SUM(CASE WHEN direction = 'In' THEN quantity ELSE -quantity END), 0)
        FROM stock_movements WHERE room_id = @RoomId AND product_id = @ProductId;
        """;

    private const string InsertSql = """
        INSERT INTO stock_movements (room_id, product_id, direction, quantity, reference, occurred_at_utc,
                                     recorded_by_user_id)
        VALUES (@RoomId, @ProductId, @Direction, @Quantity, @Reference, @OccurredAtUtc, @RecordedByUserId);
        SELECT LAST_INSERT_ID();
        """;

    private readonly IDbConnectionFactory _connectionFactory;

    public StockRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<StockLine>> GetStockAsync(int? roomId, DateTime asOfUtc, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var rows = await connection.QueryAsync<StockRow>(
            new CommandDefinition(StockSql, new { RoomId = roomId, AsOf = asOfUtc }, cancellationToken: ct));
        return rows.Select(r => new StockLine(r.RoomId, r.RoomCode, r.RoomName, r.ProductId, r.ProductName, r.Unit,
            r.Quantity, r.MinTempC, r.MaxTempC, r.MinHumidityPct, r.MaxHumidityPct, r.LastMovementAtUtc)).ToList();
    }

    public async Task<(IReadOnlyList<MovementRecord> Items, long Total)> GetMovementsAsync(int roomId,
        StockMovementQuery query, CancellationToken ct)
    {
        var sql = MovementColumns + MovementWhere + "\nORDER BY m.occurred_at_utc DESC, m.id DESC\n" +
                  "LIMIT @PageSize OFFSET @Offset;\nSELECT COUNT(*) FROM stock_movements m" + MovementWhere + ";";
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var results = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            RoomId = roomId,
            query.ProductId,
            Direction = query.Direction?.ToString(),
            query.FromUtc,
            query.ToUtc,
            query.PageSize,
            Offset = query.GetOffset()
        }, cancellationToken: ct));
        var items = (await results.ReadAsync<MovementRow>()).Select(r => r.ToRecord()).ToList();
        var total = await results.ReadSingleAsync<long>();
        return (items, total);
    }

    public async Task<MovementRecord?> GetMovementAsync(long id, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<MovementRow>(
            new CommandDefinition(MovementColumns + "\nWHERE m.id = @Id;", new { Id = id }, cancellationToken: ct));
        return row?.ToRecord();
    }

    public async Task<RecordMovementResult> RecordAsync(StockMovement movement, CancellationToken ct)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);

        await connection.ExecuteAsync(new CommandDefinition(LockRoomSql, new { movement.RoomId }, tx,
            cancellationToken: ct));
        var before = await connection.ExecuteScalarAsync<decimal>(new CommandDefinition(ProductStockSql,
            new { movement.RoomId, movement.ProductId }, tx, cancellationToken: ct));

        if (movement.Direction == StockDirection.Out && movement.Quantity > before)
        {
            await tx.RollbackAsync(ct);
            return new RecordMovementResult(false, 0, before, before); // stock can never go below zero
        }

        var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(InsertSql, new
        {
            movement.RoomId,
            movement.ProductId,
            Direction = movement.Direction.ToString(),
            movement.Quantity,
            movement.Reference,
            movement.OccurredAtUtc,
            movement.RecordedByUserId
        }, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);

        var after = movement.Direction == StockDirection.In ? before + movement.Quantity : before - movement.Quantity;
        return new RecordMovementResult(true, id, before, after);
    }

    private sealed class StockRow
    {
        public int RoomId { get; set; }
        public string RoomCode { get; set; } = "";
        public string RoomName { get; set; } = "";
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal MinTempC { get; set; }
        public decimal MaxTempC { get; set; }
        public decimal MinHumidityPct { get; set; }
        public decimal MaxHumidityPct { get; set; }
        public DateTime LastMovementAtUtc { get; set; }
    }

    private sealed class MovementRow
    {
        public long Id { get; set; }
        public int RoomId { get; set; }
        public int ProductId { get; set; }
        public StockDirection Direction { get; set; }
        public decimal Quantity { get; set; }
        public string? Reference { get; set; }
        public DateTime OccurredAtUtc { get; set; }
        public int RecordedByUserId { get; set; }
        public string ProductName { get; set; } = "";
        public string Unit { get; set; } = "";
        public string RecordedByName { get; set; } = "";

        public MovementRecord ToRecord() => new(new StockMovement
        {
            Id = Id,
            RoomId = RoomId,
            ProductId = ProductId,
            Direction = Direction,
            Quantity = Quantity,
            Reference = Reference,
            OccurredAtUtc = OccurredAtUtc,
            RecordedByUserId = RecordedByUserId
        }, ProductName, Unit, RecordedByName);
    }
}
