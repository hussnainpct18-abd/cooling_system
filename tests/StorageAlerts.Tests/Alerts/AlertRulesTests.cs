using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Tests.TestData;

namespace StorageAlerts.Tests.Alerts;

/// <summary>The rules are pure functions: room + effective conditions + weather + rule settings in, findings out.</summary>
public class AlertRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Dictionary<string, AlertRule> Rules = TestRules.Default();

    // Heat limit = -18 + 52 = 34 °C (the example from the brief). Cold limit = -25 - 5 = -30 °C.
    private static readonly Room Frozen = new()
    {
        Id = 2, LocationId = 1, Code = "KHI-02", Name = "Frozen", CoolingCapacityC = 52, HeatingCapacityC = 5
    };

    private static readonly RoomRequirement FrozenNeeds = new()
        { Id = 20, RoomId = 2, MinTempC = -25, MaxTempC = -18, MinHumidityPct = 0, MaxHumidityPct = 90 };

    // Cold limit = 2 - 5 = -3 °C. Humidity limit = 80 + 0 = 80 %.
    private static readonly Room Chilled = new()
    {
        Id = 4, LocationId = 3, Code = "ISB-01", Name = "Chilled produce", CoolingCapacityC = 30, HeatingCapacityC = 5
    };

    private static readonly RoomRequirement ChilledNeeds = new()
        { Id = 40, RoomId = 4, MinTempC = 2, MaxTempC = 6, MinHumidityPct = 0, MaxHumidityPct = 80 };

    private static EffectiveConditions Conditions(Room room, RoomRequirement needs, params StockedProduct[] products) =>
        RoomConditions.Calculate(room, needs, products);

    private static WeatherReading Obs(decimal t, decimal h = 40) => new()
        { Id = 1, ReadingType = ReadingType.Observation, ValidAtUtc = Now, TemperatureC = t, HumidityPct = h };

    private static WeatherReading Fc(int hours, decimal t, decimal h = 40) => new()
        { Id = 100 + hours, ReadingType = ReadingType.Forecast, ValidAtUtc = Now.AddHours(hours), TemperatureC = t, HumidityPct = h };

    private static LocationWeather Fresh(WeatherReading? obs, params WeatherReading[] forecast) =>
        new(false, 30, 360, obs, forecast);

    private static RuleFinding? Heat(decimal t) =>
        AlertRules.Heat(Frozen, Conditions(Frozen, FrozenNeeds), Fresh(Obs(t)), Rules, Now);

    [Fact]
    public void Heat_ObservationAboveLimit_IsCritical_WithFormulaFromTheRoom()
    {
        var finding = Heat(41);

        Assert.NotNull(finding);
        Assert.Equal(AlertSeverity.Critical, finding.Severity);
        Assert.Equal(AlertRules.HeatAbove, finding.Snapshot.RuleCode);
        Assert.Equal(34m, finding.Snapshot.Limit);
        Assert.Equal(41m, finding.Snapshot.Value);
        Assert.Contains("Heat limit 34°C = max -18°C (room requirement) + cooling capacity 52°C", finding.Snapshot.Formula);
        Assert.Equal("KHI-02", finding.Snapshot.Room.Code);
        Assert.Equal(20, finding.Snapshot.Room.RequirementId);
    }

    [Theory]
    [InlineData(32, AlertSeverity.Warning)] // exactly limit - margin
    [InlineData(33.5, AlertSeverity.Warning)]
    [InlineData(34, AlertSeverity.Warning)]  // AT the limit is not above it
    [InlineData(34.1, AlertSeverity.Critical)]
    public void Heat_Boundaries(decimal temperature, AlertSeverity expected)
    {
        Assert.Equal(expected, Heat(temperature)!.Severity);
    }

    [Fact]
    public void Heat_BelowWarningAndNoHotForecast_IsClear()
    {
        Assert.Null(AlertRules.Heat(Frozen, Conditions(Frozen, FrozenNeeds), Fresh(Obs(31.9m), Fc(5, 30)), Rules, Now));
    }

    [Fact]
    public void Heat_ForecastAboveLimit_IsWarning_AndPointsAtTheFirstHotHour()
    {
        var finding = AlertRules.Heat(Frozen, Conditions(Frozen, FrozenNeeds),
            Fresh(Obs(25), Fc(3, 30), Fc(6, 36), Fc(9, 38)), Rules, Now);

        Assert.Equal(AlertSeverity.Warning, finding!.Severity);
        Assert.Equal(AlertRules.HeatForecast, finding.Snapshot.RuleCode);
        Assert.Equal(ReadingType.Forecast, finding.Reading!.ReadingType);
        Assert.Equal(Now.AddHours(6), finding.Reading.ValidAtUtc);
    }

    [Fact]
    public void Heat_ForecastBeyondTheRuleLookahead_IsIgnored()
    {
        var rules = TestRules.Default();
        rules[AlertRules.HeatForecast].LookaheadHours = 12;

        Assert.Null(AlertRules.Heat(Frozen, Conditions(Frozen, FrozenNeeds), Fresh(Obs(25), Fc(20, 40)), rules, Now));
    }

    [Fact]
    public void Heat_RuleSwitchedOff_RaisesNothing_AndSeverityComesFromTheRule()
    {
        var rules = TestRules.Default();
        rules[AlertRules.HeatAbove].IsActive = false;
        rules[AlertRules.HeatNear].Severity = AlertSeverity.Critical;

        var finding = AlertRules.Heat(Frozen, Conditions(Frozen, FrozenNeeds), Fresh(Obs(41)), rules, Now);

        // "Above" is off, so the "near" rule (also true at 41 °C) fires with its edited severity.
        Assert.Equal(AlertRules.HeatNear, finding!.Snapshot.RuleCode);
        Assert.Equal(AlertSeverity.Critical, finding.Severity);
    }

    [Fact]
    public void Heat_ProductInStockMakesTheLimitStricter()
    {
        // Frozen chicken needs max -20 °C, stricter than the room's -18: limit = -20 + 52 = 32 °C.
        var chicken = new StockedProduct(7, "Frozen chicken", -25, -20, 0, 100);
        var finding = AlertRules.Heat(Frozen, Conditions(Frozen, FrozenNeeds, chicken), Fresh(Obs(33)), Rules, Now);

        Assert.Equal(AlertSeverity.Critical, finding!.Severity);
        Assert.Equal(32m, finding.Snapshot.Limit);
        Assert.Equal(new[] { "Frozen chicken" }, finding.Snapshot.Room.StricterBy!);
    }

    [Fact]
    public void Cold_BelowLimit_IsCritical_NearLimit_IsWarning()
    {
        var c = Conditions(Chilled, ChilledNeeds);

        var below = AlertRules.Cold(Chilled, c, Fresh(Obs(-4)), Rules, Now);
        Assert.Equal(AlertSeverity.Critical, below!.Severity);
        Assert.Equal(-3m, below.Snapshot.Limit);
        Assert.Equal("Below", below.Snapshot.Comparison);

        Assert.Equal(AlertSeverity.Warning, AlertRules.Cold(Chilled, c, Fresh(Obs(-1)), Rules, Now)!.Severity);
        Assert.Null(AlertRules.Cold(Chilled, c, Fresh(Obs(0)), Rules, Now));
    }

    [Fact]
    public void Humidity_AboveLimit_IsWarning()
    {
        var c = Conditions(Chilled, ChilledNeeds);

        Assert.Equal(AlertSeverity.Warning, AlertRules.Humidity(Chilled, c, Fresh(Obs(20, 85)), Rules, Now)!.Severity);
        Assert.Null(AlertRules.Humidity(Chilled, c, Fresh(Obs(20, 80)), Rules, Now));
    }

    [Fact]
    public void StaleWeather_RaisesStaleData_AndMarksTheWeatherFamiliesUnknown()
    {
        // Even with a scary old observation, stale data is UNKNOWN: no heat alert from it, and no clear check.
        var stale = new LocationWeather(true, 900, 360, Obs(45), []);

        var results = AlertRules.Evaluate(Frozen, Conditions(Frozen, FrozenNeeds), stale, Rules, Now);

        var staleResult = results.Single(r => r.Family == ConditionFamily.StaleData);
        Assert.Equal(AlertRules.StaleWeather, staleResult.Finding!.Snapshot.RuleCode);
        Assert.All(results.Where(r => r.Family is ConditionFamily.Heat or ConditionFamily.Cold or ConditionFamily.Humidity),
            r =>
            {
                Assert.True(r.Unknown);
                Assert.Null(r.Finding);
            });
    }

    [Fact]
    public void Conflict_IsJudgedEvenWithStaleWeather()
    {
        var milk = new StockedProduct(1, "Milk", 2, 8, 0, 100);
        var bananas = new StockedProduct(3, "Bananas", 13, 15, 85, 95);
        var needs = new RoomRequirement { Id = 10, MinTempC = 0, MaxTempC = 20, MinHumidityPct = 0, MaxHumidityPct = 100 };
        var stale = new LocationWeather(true, null, 360, null, []);

        var results = AlertRules.Evaluate(Chilled, Conditions(Chilled, needs, milk, bananas), stale, Rules, Now);

        var conflict = results.Single(r => r.Family == ConditionFamily.RequirementConflict).Finding;
        Assert.NotNull(conflict);
        Assert.Equal(AlertSeverity.Critical, conflict.Severity);
        Assert.Contains("Milk", conflict.Snapshot.Explanation);
        Assert.Contains("Bananas", conflict.Snapshot.Explanation);
    }
}
