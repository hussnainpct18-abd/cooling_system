using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>
/// A cold storage room in a location (a row of "rooms"). All rooms of a location share its weather.
/// The room's required inside range is NOT here: it lives in <see cref="RoomRequirement"/> rows (with history).
/// </summary>
public class Room
{
    public int Id { get; set; }

    public int LocationId { get; set; }

    /// <summary>Short id shown everywhere, e.g. "KHI-02".</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>e.g. "Frozen".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Active rooms are evaluated; Maintenance / Offline rooms are not.</summary>
    public RoomStatus Status { get; set; } = RoomStatus.Active;

    /// <summary>How many degrees COLDER than the outside air the cooling unit can keep the room.</summary>
    public decimal CoolingCapacityC { get; set; }

    /// <summary>How many degrees WARMER than the outside air the room can stay (heating / insulation).</summary>
    public decimal HeatingCapacityC { get; set; }

    /// <summary>How many % points DRIER than the outside air the room can stay.</summary>
    public decimal DehumidifyCapacityPct { get; set; }

    /// <summary>How much the room holds (information only), with <see cref="CapacityUnit"/>.</summary>
    public decimal? StorageCapacity { get; set; }

    public string? CapacityUnit { get; set; }

    /// <summary>False = soft deleted (history kept).</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }
}
