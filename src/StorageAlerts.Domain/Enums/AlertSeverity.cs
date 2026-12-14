namespace StorageAlerts.Domain.Enums;

/// <summary>
/// Severity of a weather alert. Not used yet: it is here because the rule engine
/// (a later milestone) will raise alerts with one of these levels.
/// </summary>
public enum AlertSeverity
{
    Warning = 1,
    Critical = 2
}
