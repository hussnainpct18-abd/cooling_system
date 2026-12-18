using StorageAlerts.Application.Alerts;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Tests.Alerts;

/// <summary>Deduplication, escalation and auto-resolve decisions.</summary>
public class AlertLifecycleTests
{
    private static FamilyResult Problem(AlertSeverity severity) => new(ConditionFamily.Heat,
        new RuleFinding(new AlertSnapshot("R", ConditionFamily.Heat, severity, "Temperature", "°C", 40, 34, 34, "Above",
            2, "f", "e", ReadingType.Observation, DateTime.UtcNow,
            new RoomSnapshot("KHI-02", "Frozen", -25, -18, 90, 52), DateTime.UtcNow), null), false);

    private static readonly FamilyResult Clear = new(ConditionFamily.Heat, null, false);
    private static readonly FamilyResult Unknown = new(ConditionFamily.Heat, null, true);

    private static Alert Open(AlertSeverity severity, int clearChecks = 0, bool forecastOnly = false) => new()
        { Id = 9, Severity = severity, State = AlertState.Open, ConsecutiveClearChecks = clearChecks, ForecastOnly = forecastOnly };

    [Fact]
    public void NewProblem_NoOpenAlert_Raises() =>
        Assert.Equal(AlertDecision.Raise, AlertLifecycle.Decide(Problem(AlertSeverity.Warning), null, 3));

    [Fact]
    public void SameProblemAgain_Repeats_NoDuplicate() =>
        Assert.Equal(AlertDecision.Repeat, AlertLifecycle.Decide(Problem(AlertSeverity.Critical), Open(AlertSeverity.Critical), 3));

    [Fact]
    public void WarningBecomesCritical_EscalatesTheSameAlert() =>
        Assert.Equal(AlertDecision.Escalate, AlertLifecycle.Decide(Problem(AlertSeverity.Critical), Open(AlertSeverity.Warning), 3));

    [Fact]
    public void CriticalSeenAsWarning_IsARepeat_SeverityNeverGoesDown() =>
        Assert.Equal(AlertDecision.Repeat, AlertLifecycle.Decide(Problem(AlertSeverity.Warning), Open(AlertSeverity.Critical), 3));

    [Theory]
    [InlineData(0, AlertDecision.ClearCheck)]
    [InlineData(1, AlertDecision.ClearCheck)]
    [InlineData(2, AlertDecision.AutoResolve)] // the 3rd clear check in a row
    public void ClearChecks_ResolveAfterN(int clearChecksSoFar, AlertDecision expected) =>
        Assert.Equal(expected, AlertLifecycle.Decide(Clear, Open(AlertSeverity.Warning, clearChecksSoFar), 3));

    [Fact]
    public void StaleData_DoesNotCountAsClear() =>
        Assert.Equal(AlertDecision.None, AlertLifecycle.Decide(Unknown, Open(AlertSeverity.Warning, 2), 3));

    [Fact]
    public void ForecastOnlyAlert_ResolvesAs_ForecastDidNotOccur()
    {
        Assert.Equal(ResolutionReason.ForecastDidNotOccur, AlertLifecycle.AutoResolveReason(Open(AlertSeverity.Warning, forecastOnly: true)));
        Assert.Equal(ResolutionReason.ConditionCleared, AlertLifecycle.AutoResolveReason(Open(AlertSeverity.Warning)));
    }
}
