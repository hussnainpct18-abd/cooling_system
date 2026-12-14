namespace StorageAlerts.Domain.Entities;

/// <summary>
/// A city/site where the company runs cold storage rooms.
/// Weather is fetched per Location (not per room), which is why it stores coordinates.
/// One object = one row of the "locations" table.
/// </summary>
public class Location
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>ISO 3166-1 alpha-2 code, e.g. "PK".</summary>
    public string CountryCode { get; set; } = string.Empty;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    /// <summary>IANA time zone, e.g. "Asia/Karachi". Used ONLY to show local time.</summary>
    public string TimeZone { get; set; } = string.Empty;

    /// <summary>False means the location was soft-deleted.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Always UTC.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Always UTC. Null until the row is changed for the first time.</summary>
    public DateTime? UpdatedAtUtc { get; set; }
}
