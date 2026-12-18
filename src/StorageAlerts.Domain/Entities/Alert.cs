using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>An alert (a row of "alerts"). See script 0010 for the deduplication rule.</summary>
public class Alert
{
    public long Id { get; set; }
    public int RoomId { get; set; }
    public ConditionFamily Family { get; set; }
    public AlertSeverity Severity { get; set; }
    public AlertState State { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public DateTime RaisedAtUtc { get; set; }
    public DateTime LastSeenAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>How many evaluations found the problem ("Seen x7").</summary>
    public int OccurrenceCount { get; set; } = 1;

    /// <summary>Clear checks in a row; reset to 0 when the problem is seen again.</summary>
    public int ConsecutiveClearChecks { get; set; }

    /// <summary>True while only forecasts (never an observation) triggered it.</summary>
    public bool ForecastOnly { get; set; }

    public DateTime? ExpectedAtUtc { get; set; }
    public long? FirstReadingId { get; set; }
    public long? LatestReadingId { get; set; }

    /// <summary>JSON of the AlertSnapshot at the time the alert was raised (audit).</summary>
    public string SnapshotJson { get; set; } = "{}";

    public long RaisedByEvaluationRunId { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public int? ResolvedByUserId { get; set; }
    public ResolutionReason? ResolutionReason { get; set; }

    /// <summary>Incremented on every change. A client that sends an older version gets 409.</summary>
    public int RowVersion { get; set; } = 1;
}
