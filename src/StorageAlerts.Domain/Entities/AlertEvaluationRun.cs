using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Domain.Entities;

/// <summary>One run of the rule engine (a row of "alert_evaluation_runs").</summary>
public class AlertEvaluationRun
{
    public long Id { get; set; }
    public EvaluationTrigger TriggerType { get; set; }
    public long? FetchRunId { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public EvaluationRunStatus Status { get; set; }
    public int RoomsEvaluated { get; set; }
    public int AlertsRaised { get; set; }
    public int AlertsEscalated { get; set; }
    public int AlertsRepeated { get; set; }
    public int AlertsResolved { get; set; }
    public string? ErrorSummary { get; set; }
}
