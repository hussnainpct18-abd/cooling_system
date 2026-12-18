using StorageAlerts.Application.Alerts;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Tests.TestData;

/// <summary>The rule settings exactly as script 0016 seeds them, so tests use the same values as the database.</summary>
public static class TestRules
{
    public static Dictionary<string, AlertRule> Default() => new[]
    {
        Rule(AlertRules.HeatAbove, ConditionFamily.Heat, RuleSource.Observation, AlertSeverity.Critical),
        Rule(AlertRules.HeatNear, ConditionFamily.Heat, RuleSource.Observation, AlertSeverity.Warning, margin: 2),
        Rule(AlertRules.HeatForecast, ConditionFamily.Heat, RuleSource.Forecast, AlertSeverity.Warning, lookahead: 48),
        Rule(AlertRules.ColdBelow, ConditionFamily.Cold, RuleSource.Observation, AlertSeverity.Critical),
        Rule(AlertRules.ColdNear, ConditionFamily.Cold, RuleSource.Observation, AlertSeverity.Warning, margin: 2),
        Rule(AlertRules.ColdForecast, ConditionFamily.Cold, RuleSource.Forecast, AlertSeverity.Warning, lookahead: 48),
        Rule(AlertRules.HumidityAbove, ConditionFamily.Humidity, RuleSource.Observation, AlertSeverity.Warning),
        Rule(AlertRules.HumidityForecast, ConditionFamily.Humidity, RuleSource.Forecast, AlertSeverity.Warning, lookahead: 48),
        Rule(AlertRules.StaleWeather, ConditionFamily.StaleData, RuleSource.None, AlertSeverity.Warning),
        Rule(AlertRules.RequirementConflict, ConditionFamily.RequirementConflict, RuleSource.None, AlertSeverity.Critical)
    }.ToDictionary(r => r.Code);

    private static AlertRule Rule(string code, ConditionFamily family, RuleSource source, AlertSeverity severity,
        decimal? margin = null, int? lookahead = null) => new()
    {
        Code = code, Name = code, Family = family, Source = source, Severity = severity, Margin = margin,
        LookaheadHours = lookahead, IsActive = true
    };
}
