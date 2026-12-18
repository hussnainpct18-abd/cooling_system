using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Stock;

/// <summary>One product's derived stock in a room (only products with a quantity above zero are listed).</summary>
public sealed record StockItemResponse(
    int ProductId,
    string ProductName,
    string Unit,
    decimal Quantity,
    decimal MinTempC,
    decimal MaxTempC,
    decimal MinHumidityPct,
    decimal MaxHumidityPct,
    DateTime LastMovementAtUtc);

/// <summary>GET /api/rooms/{id}/stock: the stock at <c>AsOfUtc</c> = SUM(In) - SUM(Out) of all movements up to then.</summary>
public sealed record RoomStockResponse(int RoomId, DateTime AsOfUtc, IReadOnlyList<StockItemResponse> Items);

/// <summary>Filters for GET /api/rooms/{id}/stock-movements.</summary>
public sealed record StockMovementQuery : PagedQuery
{
    public int? ProductId { get; init; }
    public StockDirection? Direction { get; init; }

    /// <summary>Movements at or after this time (UTC).</summary>
    public DateTime? FromUtc { get; init; }

    /// <summary>Movements before this time (UTC, exclusive).</summary>
    public DateTime? ToUtc { get; init; }
}

/// <summary>One movement (newest first in the list).</summary>
public sealed record StockMovementResponse(
    long Id,
    int RoomId,
    int ProductId,
    string ProductName,
    string Unit,
    StockDirection Direction,
    decimal Quantity,
    string? Reference,
    DateTime OccurredAtUtc,
    int RecordedByUserId,
    string RecordedByName);

/// <summary>Body for POST /api/rooms/{id}/stock-movements. The time is the server's clock.</summary>
public sealed record RecordMovementRequest
{
    public int ProductId { get; init; }
    public StockDirection Direction { get; init; }

    /// <summary>Always positive; Direction says whether it adds or takes away.</summary>
    public decimal Quantity { get; init; }

    /// <summary>Delivery note, order number or a short note. Optional, max 200 characters.</summary>
    public string? Reference { get; init; }
}

/// <summary>The saved movement and the product's stock in the room right after it.</summary>
public sealed record RecordMovementResponse(StockMovementResponse Movement, decimal QuantityAfter);
