using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>
/// One weather value for one location (a row of "weather_readings").
/// Append-only: once stored it is never changed, so alerts can reference it for audit.
/// </summary>
public class WeatherReading
{
    public long Id { get; set; }
    public int LocationId { get; set; }
    public long FetchRunId { get; set; }
    public ReadingType ReadingType { get; set; }

    /// <summary>The time the weather applies to (UTC).</summary>
    public DateTime ValidAtUtc { get; set; }

    /// <summary>When we downloaded it (UTC).</summary>
    public DateTime FetchedAtUtc { get; set; }

    public decimal TemperatureC { get; set; }
    public decimal HumidityPct { get; set; }

    /// <summary>Which provider it came from, e.g. "open-meteo".</summary>
    public string Source { get; set; } = string.Empty;
}
