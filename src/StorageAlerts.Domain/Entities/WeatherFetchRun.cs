using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>One weather ingestion run (a row of "weather_fetch_runs").</summary>
public class WeatherFetchRun
{
    public long Id { get; set; }
    public FetchTriggerType TriggerType { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public FetchRunStatus Status { get; set; }
    public int LocationsTotal { get; set; }
    public int LocationsSucceeded { get; set; }
    public int LocationsFailed { get; set; }
    public int ReadingsStored { get; set; }
    public string? ErrorSummary { get; set; }
}
