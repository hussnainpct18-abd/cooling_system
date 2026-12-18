using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Stock;

/// <summary>A product's derived stock in one room, with the product's range (one SQL row).</summary>
public sealed record StockLine(
    int RoomId,
    string RoomCode,
    string RoomName,
    int ProductId,
    string ProductName,
    string Unit,
    decimal Quantity,
    decimal MinTempC,
    decimal MaxTempC,
    decimal MinHumidityPct,
    decimal MaxHumidityPct,
    DateTime LastMovementAtUtc);

/// <summary>A movement with the product's name and unit and the recorder's name.</summary>
public sealed record MovementRecord(StockMovement Movement, string ProductName, string Unit, string RecordedByName);

/// <summary>
/// What happened to a recorded movement. <c>Accepted</c> is false when an Out would take more than the stock;
/// nothing was saved then. <c>QuantityBefore</c> is the stock before (for the error message).
/// </summary>
public sealed record RecordMovementResult(bool Accepted, long MovementId, decimal QuantityBefore, decimal QuantityAfter);

/// <summary>Stock movements and the stock derived from them.</summary>
public interface IStockRepository
{
    /// <summary>
    /// SUM(In) - SUM(Out) per room and product of the movements up to <paramref name="asOfUtc"/>,
    /// only lines above zero. <paramref name="roomId"/> null = every room.
    /// </summary>
    Task<IReadOnlyList<StockLine>> GetStockAsync(int? roomId, DateTime asOfUtc, CancellationToken ct);

    Task<(IReadOnlyList<MovementRecord> Items, long Total)> GetMovementsAsync(int roomId, StockMovementQuery query,
        CancellationToken ct);

    Task<MovementRecord?> GetMovementAsync(long id, CancellationToken ct);

    /// <summary>
    /// Saves a movement. In ONE transaction it locks the room row, reads the product's current stock and,
    /// for an Out, refuses (Accepted = false) when the quantity is larger than the stock. Locking the room
    /// means two people taking the last box at the same moment cannot both succeed.
    /// </summary>
    Task<RecordMovementResult> RecordAsync(StockMovement movement, CancellationToken ct);
}
