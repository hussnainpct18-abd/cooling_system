namespace StorageAlerts.Domain.Enums;

/// <summary>
/// Severity of an alert. The ORDER matters: Critical &gt; Warning, so "escalate" is a simple comparison.
/// Stored as text in MySQL ENUM columns (alerts.severity, alert_events.*_severity).
/// </summary>
public enum AlertSeverity
{
    Warning = 1,
    Critical = 2
}
