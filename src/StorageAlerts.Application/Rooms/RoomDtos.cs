using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Rooms;

/// <summary>Filters for GET /api/rooms (query string).</summary>
public sealed record RoomQuery
{
    /// <summary>Only rooms of this location.</summary>
    public int? LocationId { get; init; }

    /// <summary>Only rooms with this status.</summary>
    public RoomStatus? Status { get; init; }

    /// <summary>Part of the code or name, e.g. "KHI".</summary>
    public string? Search { get; init; }

    /// <summary>Also list deactivated (soft deleted) rooms. Default false.</summary>
    public bool IncludeInactive { get; init; }
}

/// <summary>The room's effective inside range right now (room requirement made stricter by its products).</summary>
public sealed record EffectiveRangeResponse(
    decimal MinTempC,
    decimal MaxTempC,
    decimal MinHumidityPct,
    decimal MaxHumidityPct,
    bool HasConflict);

/// <summary>A room as returned by GET /api/rooms and GET /api/rooms/{id}.</summary>
/// <remarks>
/// <c>Effective</c>: null only if the room has no requirement yet (should not happen: one is created with the room).<br/>
/// <c>HeatLimitC</c> / <c>ColdLimitC</c> / <c>HumidityLimitPct</c>: the outside weather the room can handle.<br/>
/// <c>OpenCritical</c> / <c>OpenWarning</c>: alerts of this room that are not resolved.
/// </remarks>
public sealed record RoomResponse(
    int Id,
    int LocationId,
    string LocationName,
    string TimeZone,
    string Code,
    string Name,
    RoomStatus Status,
    bool IsActive,
    decimal? StorageCapacity,
    string? CapacityUnit,
    decimal CoolingCapacityC,
    decimal HeatingCapacityC,
    decimal DehumidifyCapacityPct,
    EffectiveRangeResponse? Effective,
    decimal? HeatLimitC,
    decimal? ColdLimitC,
    decimal? HumidityLimitPct,
    int OpenCritical,
    int OpenWarning,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

/// <summary>Fields shared by create and update (one validator checks both).</summary>
public interface IRoomRequest
{
    int LocationId { get; }
    string Code { get; }
    string Name { get; }
    decimal? StorageCapacity { get; }
    string? CapacityUnit { get; }
    decimal CoolingCapacityC { get; }
    decimal HeatingCapacityC { get; }
    decimal DehumidifyCapacityPct { get; }
}

/// <summary>Body for POST /api/rooms. Also creates the room's first requirement (effective now).</summary>
public sealed record CreateRoomRequest : IRoomRequest
{
    public int LocationId { get; init; }

    /// <summary>Unique short code, e.g. "KHI-03".</summary>
    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
    public decimal? StorageCapacity { get; init; }

    /// <summary>e.g. "pallets". Required when StorageCapacity is set.</summary>
    public string? CapacityUnit { get; init; }

    /// <summary>How many degrees colder than outside the room can stay.</summary>
    public decimal CoolingCapacityC { get; init; }

    /// <summary>How many degrees warmer than outside the room can stay.</summary>
    public decimal HeatingCapacityC { get; init; }

    /// <summary>How many % points drier than outside the room can stay.</summary>
    public decimal DehumidifyCapacityPct { get; init; }

    public decimal MinTempC { get; init; }
    public decimal MaxTempC { get; init; }
    public decimal MinHumidityPct { get; init; }
    public decimal MaxHumidityPct { get; init; }
}

/// <summary>Body for PUT /api/rooms/{id}. The requirement is NOT here: add a new one instead (history).</summary>
public sealed record UpdateRoomRequest : IRoomRequest
{
    public int LocationId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public decimal? StorageCapacity { get; init; }
    public string? CapacityUnit { get; init; }
    public decimal CoolingCapacityC { get; init; }
    public decimal HeatingCapacityC { get; init; }
    public decimal DehumidifyCapacityPct { get; init; }
}

/// <summary>Body for PUT /api/rooms/{id}/status.</summary>
public sealed record ChangeRoomStatusRequest
{
    public RoomStatus Status { get; init; }

    /// <summary>Optional reason, kept on the resolved alerts' timeline.</summary>
    public string? Note { get; init; }
}

/// <summary>Answer of a status change / deactivation: the room, and how many open alerts were resolved.</summary>
public sealed record RoomStatusChangeResponse(RoomResponse Room, int AlertsResolved);

/// <summary>Where a requirement row stands in time.</summary>
public enum RequirementPeriod
{
    Past,
    Current,
    Upcoming
}

/// <summary>One row of a room's requirement history.</summary>
/// <remarks><c>CreatedByName</c>: null when the row was created by a migration.</remarks>
public sealed record RequirementResponse(
    int Id,
    int RoomId,
    DateTime EffectiveFromUtc,
    decimal MinTempC,
    decimal MaxTempC,
    decimal MinHumidityPct,
    decimal MaxHumidityPct,
    RequirementPeriod Period,
    string? CreatedByName,
    DateTime CreatedAtUtc);

/// <summary>Body for POST /api/rooms/{id}/requirements. A NEW row; older rows stay for history.</summary>
public sealed record CreateRequirementRequest
{
    /// <summary>When it starts to apply (UTC). Empty = now. Not in the past.</summary>
    public DateTime? EffectiveFromUtc { get; init; }

    public decimal MinTempC { get; init; }
    public decimal MaxTempC { get; init; }
    public decimal MinHumidityPct { get; init; }
    public decimal MaxHumidityPct { get; init; }
}

/// <summary>
/// GET /api/rooms/{id}/conditions: everything the room page shows about limits, calculated by the backend.
/// </summary>
/// <remarks>
/// <c>Requirement</c>: the room requirement that applies now.<br/>
/// <c>MinTemp</c> ... <c>MaxHumidity</c>: the effective range, each edge with who set it.<br/>
/// <c>StricterProducts</c>: products in stock that made the range stricter (empty = the room requirement alone).<br/>
/// <c>Conflicts</c>: needs that cannot all be met (empty = none).<br/>
/// <c>NextRisk</c>: worst forecast hour per family in the next <c>NextRiskHours</c> hours vs the limits (empty without forecast).<br/>
/// <c>WeatherIsStale</c>: true when the city's data is too old to trust (the risk is then unknown).<br/>
/// <c>PreviewProduct</c>: set when ?withProductId= was given: the answer is "as if this product were in stock".
/// </remarks>
public sealed record RoomConditionsResponse(
    int RoomId,
    DateTime CalculatedAtUtc,
    RequirementResponse Requirement,
    EffectiveBound MinTemp,
    EffectiveBound MaxTemp,
    EffectiveBound MinHumidity,
    EffectiveBound MaxHumidity,
    IReadOnlyList<StockedProduct> StricterProducts,
    IReadOnlyList<RequirementConflictInfo> Conflicts,
    decimal HeatLimitC,
    decimal ColdLimitC,
    decimal HumidityLimitPct,
    string HeatFormula,
    string ColdFormula,
    string HumidityFormula,
    int NextRiskHours,
    IReadOnlyList<RiskItem> NextRisk,
    bool WeatherIsStale,
    StockedProduct? PreviewProduct);
