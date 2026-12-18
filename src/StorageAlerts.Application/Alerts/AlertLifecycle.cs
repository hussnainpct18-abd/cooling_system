using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Alerts;

/// <summary>What the engine does with one room + family in one run.</summary>
public enum AlertDecision
{
    /// <summary>Nothing to do.</summary>
    None,
    /// <summary>New problem, no open alert: create one.</summary>
    Raise,
    /// <summary>Open Warning, now Critical: raise the severity of the SAME alert.</summary>
    Escalate,
    /// <summary>Open alert, same (or lower) severity: count it again ("Seen +1").</summary>
    Repeat,
    /// <summary>Open alert, problem gone: count one clear check.</summary>
    ClearCheck,
    /// <summary>Open alert, problem gone for N checks in a row: resolve it.</summary>
    AutoResolve
}

/// <summary>
/// The deduplication / escalation / auto-resolve rules, as one pure function (unit-tested).
/// Severity never goes DOWN on an open alert: a Critical that becomes a Warning stays Critical,
/// so a manager never misses that it was Critical.
/// </summary>
public static class AlertLifecycle
{
    public static AlertDecision Decide(FamilyResult result, Alert? openAlert, int clearChecksToResolve)
    {
        if (result.Unknown)
        {
            return AlertDecision.None; // stale data: neither raise from it nor count it as clear
        }

        if (result.Finding is { } finding)
        {
            if (openAlert is null) return AlertDecision.Raise;
            return finding.Severity > openAlert.Severity ? AlertDecision.Escalate : AlertDecision.Repeat;
        }

        if (openAlert is null) return AlertDecision.None;
        return openAlert.ConsecutiveClearChecks + 1 >= clearChecksToResolve
            ? AlertDecision.AutoResolve
            : AlertDecision.ClearCheck;
    }

    /// <summary>Why the system resolved it: a forecast that never showed up in an observation "did not occur".</summary>
    public static ResolutionReason AutoResolveReason(Alert alert) =>
        alert.ForecastOnly ? ResolutionReason.ForecastDidNotOccur : ResolutionReason.ConditionCleared;
}
