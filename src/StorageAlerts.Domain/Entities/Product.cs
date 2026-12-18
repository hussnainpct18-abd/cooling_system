namespace StorageAlerts.Domain.Entities;

/// <summary>A product that can be stored, with the conditions it needs.</summary>
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Unit of measure for quantities, e.g. "kg".</summary>
    public string Unit { get; set; } = string.Empty;

    public decimal MinTempC { get; set; }
    public decimal MaxTempC { get; set; }
    public decimal MinHumidityPct { get; set; }
    public decimal MaxHumidityPct { get; set; }

    /// <summary>False = soft deleted (history kept).</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}
