namespace StorageAlerts.Application.Products;

/// <summary>A room that holds some of a product right now.</summary>
public sealed record ProductHolding(int RoomId, string RoomCode, string RoomName, decimal Quantity);

/// <summary>A product as returned by the API, with the rooms that hold it now.</summary>
public sealed record ProductResponse(
    int Id,
    string Name,
    string Unit,
    decimal MinTempC,
    decimal MaxTempC,
    decimal MinHumidityPct,
    decimal MaxHumidityPct,
    bool IsActive,
    IReadOnlyList<ProductHolding> HeldIn,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

/// <summary>Fields of POST and PUT /api/products (the same for both).</summary>
public sealed record ProductRequest
{
    public string Name { get; init; } = string.Empty;

    /// <summary>Unit of measure, e.g. "kg", "litre", "box".</summary>
    public string Unit { get; init; } = string.Empty;

    public decimal MinTempC { get; init; }
    public decimal MaxTempC { get; init; }
    public decimal MinHumidityPct { get; init; }
    public decimal MaxHumidityPct { get; init; }

    /// <summary>PUT only: true reactivates, false deactivates, empty = unchanged. Ignored by POST.</summary>
    public bool? IsActive { get; init; }
}
