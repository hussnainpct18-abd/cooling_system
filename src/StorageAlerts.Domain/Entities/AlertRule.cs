using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>
/// The tunable settings of one alert rule (a row of "alert_rules"). The rule's logic is in code
/// (AlertRules.cs); an Administrator can change severity, margin, lookahead and on/off.
/// </summary>
public class AlertRule
{
    /// <summary>e.g. "HEAT_OBSERVED_ABOVE_LIMIT". The key; the code knows each one.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ConditionFamily Family { get; set; }
    public RuleSource Source { get; set; }
    public AlertSeverity Severity { get; set; }

    /// <summary>"Near the limit" distance (°C); null when the rule has no margin.</summary>
    public decimal? Margin { get; set; }

    /// <summary>How far ahead a Forecast rule looks; null for other rules.</summary>
    public int? LookaheadHours { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public int? UpdatedByUserId { get; set; }
}
