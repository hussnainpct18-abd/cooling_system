namespace StorageAlerts.Domain.Entities;

/// <summary>The result of fetching ONE location inside a run (a row of "weather_fetch_attempts").</summary>
public class WeatherFetchAttempt
{
    public long Id { get; set; }
    public long RunId { get; set; }
    public int LocationId { get; set; }
    public bool Succeeded { get; set; }
    public int? HttpStatus { get; set; }
    public int DurationMs { get; set; }
    public int ReadingsStored { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
