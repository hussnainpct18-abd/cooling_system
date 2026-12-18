namespace StorageAlerts.Domain.Entities;

/// <summary>
/// The inside conditions a room must keep, from <see cref="EffectiveFromUtc"/> on. Never updated:
/// a change is a new row, so the history shows which requirement applied at any moment.
/// </summary>
public class RoomRequirement
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public DateTime EffectiveFromUtc { get; set; }
    public decimal MinTempC { get; set; }
    public decimal MaxTempC { get; set; }
    public decimal MinHumidityPct { get; set; }
    public decimal MaxHumidityPct { get; set; }

    /// <summary>Null = created by a migration (copied from the old rooms table).</summary>
    public int? CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
