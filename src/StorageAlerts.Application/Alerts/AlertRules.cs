using StorageAlerts.Application.Common;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Alerts;

/// <summary>The weather the rules look at for one location.</summary>
/// <remarks>
/// <c>IsStale</c>: True if the last successful fetch is too old (or there was none).<br/>
/// <c>AgeMinutes</c>: Minutes since the last successful fetch, null if never.<br/>
/// <c>StaleAfterMinutes</c>: The configured limit (Weather:StaleAfterMinutes).<br/>
/// <c>Observation</c>: Latest observation, or null.<br/>
/// <c>Forecast</c>: Latest forecast hours from the current hour on, oldest first.<br/>
/// </remarks>
public sealed record LocationWeather(
    bool IsStale,
    int? AgeMinutes,
    int StaleAfterMinutes,
    WeatherReading? Observation,
    IReadOnlyList<WeatherReading> Forecast);

/// <summary>A problem found by one rule. Reading is null for StaleData and RequirementConflict.</summary>
public sealed record RuleFinding(AlertSnapshot Snapshot, WeatherReading? Reading)
{
    public ConditionFamily Family => Snapshot.Family;
    public AlertSeverity Severity => Snapshot.Severity;
}

/// <summary>The rules' verdict for one room and one family.</summary>
/// <remarks>
/// <c>Finding</c>: The problem, or null when the family is clear.<br/>
/// <c>Unknown</c>: True when the data is stale: neither a problem nor clear (do not count a clear check).<br/>
/// </remarks>
public sealed record FamilyResult(ConditionFamily Family, RuleFinding? Finding, bool Unknown);

/// <summary>
/// The alert rules, as PURE functions: room conditions + weather + rule settings in, findings out.
/// No database, no clock (the time is passed in), so every rule is unit-tested with plain values.
///
/// The LIMITS come from <see cref="EffectiveConditions"/> (room requirement + products + capacities).
/// The SETTINGS (severity, margin, lookahead, on/off) come from the alert_rules table, edited by an
/// Administrator. A rule that is switched off is skipped.
///
/// Per family the rules are tried in order and the first match wins: observation above the limit,
/// observation near the limit, then forecast (what is happening now beats what may happen).
/// </summary>
public static class AlertRules
{
    public const string HeatAbove = "HEAT_OBSERVED_ABOVE_LIMIT";
    public const string HeatNear = "HEAT_OBSERVED_NEAR_LIMIT";
    public const string HeatForecast = "HEAT_FORECAST_ABOVE_LIMIT";
    public const string ColdBelow = "COLD_OBSERVED_BELOW_LIMIT";
    public const string ColdNear = "COLD_OBSERVED_NEAR_LIMIT";
    public const string ColdForecast = "COLD_FORECAST_BELOW_LIMIT";
    public const string HumidityAbove = "HUMIDITY_OBSERVED_ABOVE_LIMIT";
    public const string HumidityForecast = "HUMIDITY_FORECAST_ABOVE_LIMIT";
    public const string StaleWeather = "STALE_WEATHER_DATA";
    public const string RequirementConflict = "REQUIREMENT_CONFLICT";

    /// <summary>Every rule code the code implements (the alert_rules table has one row per code).</summary>
    public static readonly string[] AllCodes =
    [
        HeatAbove, HeatNear, HeatForecast, ColdBelow, ColdNear, ColdForecast, HumidityAbove, HumidityForecast,
        StaleWeather, RequirementConflict
    ];

    public static IReadOnlyList<FamilyResult> Evaluate(Room room, EffectiveConditions conditions,
        LocationWeather weather, IReadOnlyDictionary<string, AlertRule> rules, DateTime nowUtc)
    {
        // A conflict between products does not depend on the weather: always judged.
        var conflict = new FamilyResult(ConditionFamily.RequirementConflict,
            Conflict(room, conditions, rules, nowUtc), false);

        if (weather.IsStale)
        {
            // Old data is UNKNOWN, never "safe": raise StaleData, and do not judge (or clear) the others.
            return
            [
                new FamilyResult(ConditionFamily.Heat, null, Unknown: true),
                new FamilyResult(ConditionFamily.Cold, null, Unknown: true),
                new FamilyResult(ConditionFamily.Humidity, null, Unknown: true),
                new FamilyResult(ConditionFamily.StaleData, Stale(room, conditions, weather, rules, nowUtc), false),
                conflict
            ];
        }

        return
        [
            new FamilyResult(ConditionFamily.Heat, Heat(room, conditions, weather, rules, nowUtc), false),
            new FamilyResult(ConditionFamily.Cold, Cold(room, conditions, weather, rules, nowUtc), false),
            new FamilyResult(ConditionFamily.Humidity, Humidity(room, conditions, weather, rules, nowUtc), false),
            new FamilyResult(ConditionFamily.StaleData, null, false),
            conflict
        ];
    }

    /// <summary>Heat: outside air hotter than the cooling unit can handle (limit = effective max + cooling capacity).</summary>
    public static RuleFinding? Heat(Room room, EffectiveConditions c, LocationWeather weather,
        IReadOnlyDictionary<string, AlertRule> rules, DateTime nowUtc)
    {
        var limit = c.HeatLimitC;

        if (weather.Observation is { } obs)
        {
            if (Active(rules, HeatAbove) is { } above && obs.TemperatureC > limit)
            {
                return Finding(above, "Temperature", "°C", obs.TemperatureC, limit, limit, "Above", c.HeatFormula,
                    $"Outside {Units.C(obs.TemperatureC)} is above the heat limit {Units.C(limit)}.", obs, room, c, nowUtc);
            }

            if (Active(rules, HeatNear) is { Margin: { } margin } near && obs.TemperatureC >= limit - margin)
            {
                return Finding(near, "Temperature", "°C", obs.TemperatureC, limit - margin, limit, "Above",
                    $"{c.HeatFormula} Warning from {Units.C(limit - margin)} (margin {Units.C(margin)}).",
                    $"Outside {Units.C(obs.TemperatureC)} is within {Units.C(margin)} of the heat limit {Units.C(limit)}.",
                    obs, room, c, nowUtc);
            }
        }

        if (Active(rules, HeatForecast) is { } forecastRule
            && InWindow(weather, forecastRule, nowUtc).FirstOrDefault(f => f.TemperatureC > limit) is { } hot)
        {
            return Finding(forecastRule, "Temperature", "°C", hot.TemperatureC, limit, limit, "Above",
                $"{c.HeatFormula} Forecast window {forecastRule.LookaheadHours} h.",
                $"Forecast {Units.C(hot.TemperatureC)} is above the heat limit {Units.C(limit)}.", hot, room, c, nowUtc);
        }

        return null;
    }

    /// <summary>Cold: outside air colder than the room can stay warm against (limit = effective min - heating capacity).</summary>
    public static RuleFinding? Cold(Room room, EffectiveConditions c, LocationWeather weather,
        IReadOnlyDictionary<string, AlertRule> rules, DateTime nowUtc)
    {
        var limit = c.ColdLimitC;

        if (weather.Observation is { } obs)
        {
            if (Active(rules, ColdBelow) is { } below && obs.TemperatureC < limit)
            {
                return Finding(below, "Temperature", "°C", obs.TemperatureC, limit, limit, "Below", c.ColdFormula,
                    $"Outside {Units.C(obs.TemperatureC)} is below the cold limit {Units.C(limit)}.", obs, room, c, nowUtc);
            }

            if (Active(rules, ColdNear) is { Margin: { } margin } near && obs.TemperatureC <= limit + margin)
            {
                return Finding(near, "Temperature", "°C", obs.TemperatureC, limit + margin, limit, "Below",
                    $"{c.ColdFormula} Warning from {Units.C(limit + margin)} (margin {Units.C(margin)}).",
                    $"Outside {Units.C(obs.TemperatureC)} is within {Units.C(margin)} of the cold limit {Units.C(limit)}.",
                    obs, room, c, nowUtc);
            }
        }

        if (Active(rules, ColdForecast) is { } forecastRule
            && InWindow(weather, forecastRule, nowUtc).FirstOrDefault(f => f.TemperatureC < limit) is { } cold)
        {
            return Finding(forecastRule, "Temperature", "°C", cold.TemperatureC, limit, limit, "Below",
                $"{c.ColdFormula} Forecast window {forecastRule.LookaheadHours} h.",
                $"Forecast {Units.C(cold.TemperatureC)} is below the cold limit {Units.C(limit)}.", cold, room, c, nowUtc);
        }

        return null;
    }

    /// <summary>Humidity: outside air wetter than the room can dry (limit = effective max humidity + dehumidify capacity).</summary>
    public static RuleFinding? Humidity(Room room, EffectiveConditions c, LocationWeather weather,
        IReadOnlyDictionary<string, AlertRule> rules, DateTime nowUtc)
    {
        var limit = c.HumidityLimitPct;

        if (weather.Observation is { } obs && Active(rules, HumidityAbove) is { } above && obs.HumidityPct > limit)
        {
            return Finding(above, "Humidity", "%", obs.HumidityPct, limit, null, "Above", c.HumidityFormula,
                $"Outside humidity {Units.P(obs.HumidityPct)} is above the limit {Units.P(limit)}.", obs, room, c, nowUtc);
        }

        if (Active(rules, HumidityForecast) is { } forecastRule
            && InWindow(weather, forecastRule, nowUtc).FirstOrDefault(f => f.HumidityPct > limit) is { } wet)
        {
            return Finding(forecastRule, "Humidity", "%", wet.HumidityPct, limit, null, "Above",
                $"{c.HumidityFormula} Forecast window {forecastRule.LookaheadHours} h.",
                $"Forecast humidity {Units.P(wet.HumidityPct)} is above the limit {Units.P(limit)}.", wet, room, c, nowUtc);
        }

        return null;
    }

    /// <summary>StaleData: no fresh weather, so the room's risk is unknown.</summary>
    public static RuleFinding? Stale(Room room, EffectiveConditions c, LocationWeather weather,
        IReadOnlyDictionary<string, AlertRule> rules, DateTime nowUtc)
    {
        if (Active(rules, StaleWeather) is not { } rule)
        {
            return null;
        }

        var explanation = weather.AgeMinutes is null
            ? "No weather has ever been fetched for this city: the risk is unknown."
            : $"The newest weather is {weather.AgeMinutes} min old (limit {weather.StaleAfterMinutes} min): the risk is unknown.";
        return Finding(rule, "DataAge", "min", weather.AgeMinutes, weather.StaleAfterMinutes, null, "Above",
            $"Weather older than {weather.StaleAfterMinutes} min (Weather:StaleAfterMinutes) is treated as unknown, never as safe.",
            explanation, null, room, c, nowUtc);
    }

    /// <summary>RequirementConflict: the products in stock (and the room requirement) need ranges that do not overlap.</summary>
    public static RuleFinding? Conflict(Room room, EffectiveConditions c, IReadOnlyDictionary<string, AlertRule> rules,
        DateTime nowUtc)
    {
        if (c.Conflicts.Count == 0 || Active(rules, RequirementConflict) is not { } rule)
        {
            return null;
        }

        // Temperature first (the more dangerous one), then humidity.
        var conflict = c.Conflicts[0];
        var isTemperature = conflict.Measure == "Temperature";
        return Finding(rule, conflict.Measure, isTemperature ? "°C" : "%", conflict.NeedsMore.Min,
            conflict.NeedsLess.Max, null, "Above",
            $"Effective minimum {Fmt(conflict.NeedsMore.Min, isTemperature)} ({conflict.NeedsMore.Name}) is above the effective maximum {Fmt(conflict.NeedsLess.Max, isTemperature)} ({conflict.NeedsLess.Name}).",
            conflict.Message, null, room, c, nowUtc);
    }

    private static string Fmt(decimal value, bool isTemperature) => isTemperature ? Units.C(value) : Units.P(value);

    /// <summary>The rule's settings if it exists and is switched on; null otherwise.</summary>
    private static AlertRule? Active(IReadOnlyDictionary<string, AlertRule> rules, string code) =>
        rules.TryGetValue(code, out var rule) && rule.IsActive ? rule : null;

    /// <summary>Forecast hours from now up to the rule's lookahead.</summary>
    private static IEnumerable<WeatherReading> InWindow(LocationWeather weather, AlertRule rule, DateTime nowUtc)
    {
        var end = nowUtc.AddHours(rule.LookaheadHours ?? 48);
        return weather.Forecast.Where(f => f.ValidAtUtc <= end);
    }

    private static RuleFinding Finding(AlertRule rule, string measure, string unit, decimal? value, decimal limit,
        decimal? criticalLimit, string comparison, string formula, string explanation, WeatherReading? reading,
        Room room, EffectiveConditions c, DateTime nowUtc) =>
        new(new AlertSnapshot(rule.Code, rule.Family, rule.Severity, measure, unit, value, limit, criticalLimit,
                comparison, rule.Margin, formula, explanation, reading?.ReadingType, reading?.ValidAtUtc,
                new RoomSnapshot(room.Code, room.Name, c.MinTemp.Value, c.MaxTemp.Value, c.MaxHumidity.Value,
                    room.CoolingCapacityC, c.MinHumidity.Value, room.HeatingCapacityC, room.DehumidifyCapacityPct,
                    c.StricterProducts.Select(p => p.Name).ToList(), c.Requirement.Id),
                nowUtc),
            reading);
}
