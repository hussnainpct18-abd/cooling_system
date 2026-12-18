using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>One timeline entry of an alert (a row of "alert_events"). Append-only.</summary>
public class AlertEvent
{
    public long Id { get; set; }
    public long AlertId { get; set; }
    public AlertEventType EventType { get; set; }
    public DateTime AtUtc { get; set; }

    /// <summary>Null = the system (rule engine).</summary>
    public int? UserId { get; set; }

    public AlertSeverity? FromSeverity { get; set; }
    public AlertSeverity? ToSeverity { get; set; }
    public string? Note { get; set; }
    public long? EvaluationRunId { get; set; }
}
