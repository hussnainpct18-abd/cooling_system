using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>One movement of a product into or out of a room. Append-only: stock is derived from these rows.</summary>
public class StockMovement
{
    public long Id { get; set; }
    public int RoomId { get; set; }
    public int ProductId { get; set; }
    public StockDirection Direction { get; set; }

    /// <summary>Always positive; the direction says whether it adds or takes away.</summary>
    public decimal Quantity { get; set; }

    public string? Reference { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public int RecordedByUserId { get; set; }
}
