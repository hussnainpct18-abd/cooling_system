using System.ComponentModel.DataAnnotations;

namespace StorageAlerts.Application.Alerts;

/// <summary>
/// The "Alerts" section of appsettings.json. Checked at startup.
/// The per-rule settings (severity, margins, lookahead, on/off) moved to the alert_rules table in Part 3,
/// so an Administrator can change them without a restart.
/// </summary>
public sealed class AlertOptions
{
    public const string SectionName = "Alerts";

    /// <summary>Clear runs in a row before an open alert resolves itself.</summary>
    [Range(1, 50)]
    public int ClearChecksToResolve { get; set; } = 3;
}
