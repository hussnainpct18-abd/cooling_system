using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Application.Stock;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Tests.TestData;

namespace StorageAlerts.Tests.Alerts;

/// <summary>The engine run with fake repositories: what it saves for each decision.</summary>
public class AlertEvaluationServiceTests
{
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly IRoomRequirementRepository _requirements = Substitute.For<IRoomRequirementRepository>();
    private readonly IStockRepository _stock = Substitute.For<IStockRepository>();
    private readonly IAlertRuleRepository _rules = Substitute.For<IAlertRuleRepository>();
    private readonly IWeatherReadingRepository _readings = Substitute.For<IWeatherReadingRepository>();
    private readonly IWeatherFetchRunRepository _fetchRuns = Substitute.For<IWeatherFetchRunRepository>();
    private readonly IAlertRepository _alerts = Substitute.For<IAlertRepository>();
    private readonly IAlertEvaluationRunRepository _runs = Substitute.For<IAlertEvaluationRunRepository>();
    private readonly IDistributedLock _lock = Substitute.For<IDistributedLock>();

    private static readonly Room Frozen = new()
    {
        Id = 2, LocationId = 1, Code = "KHI-02", Name = "Frozen", Status = RoomStatus.Active,
        CoolingCapacityC = 52, HeatingCapacityC = 5, IsActive = true
    };

    private static readonly RoomRequirement FrozenNeeds = new()
        { Id = 20, RoomId = 2, MinTempC = -25, MaxTempC = -18, MinHumidityPct = 0, MaxHumidityPct = 90 };

    public AlertEvaluationServiceTests()
    {
        _lock.TryAcquireAsync(default!, default).ReturnsForAnyArgs(Substitute.For<IAsyncDisposable>());
        _runs.CreateAsync(default!, default).ReturnsForAnyArgs(5L);
        _rooms.GetEvaluableAsync(Arg.Any<CancellationToken>()).Returns([Frozen]);
        _requirements.GetCurrentForAllAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, RoomRequirement> { [2] = FrozenNeeds });
        _stock.GetStockAsync(null, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns([]);
        _rules.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(TestRules.Default().Values.Select(r => (r, (string?)null)).ToList());
        _fetchRuns.GetLastSuccessfulFetchAsync(1, Arg.Any<CancellationToken>()).Returns(DateTime.UtcNow.AddMinutes(-10));
        _readings.GetLatestForecastAsync(1, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns([]);
        _alerts.RaiseAsync(default!, default!, default).ReturnsForAnyArgs(77L);
    }

    private AlertEvaluationService CreateService() => new(_rooms, _requirements, _stock, _rules, _readings, _fetchRuns, _alerts, _runs,
        _lock, Options.Create(new AlertOptions()), Options.Create(new WeatherOptions()), TimeProvider.System,
        NullLogger<AlertEvaluationService>.Instance);

    private void ObservationIs(decimal temperature) =>
        _readings.GetLatestObservationAsync(1, Arg.Any<CancellationToken>()).Returns(new WeatherReading
        {
            Id = 501, LocationId = 1, ReadingType = ReadingType.Observation, ValidAtUtc = DateTime.UtcNow,
            TemperatureC = temperature, HumidityPct = 40
        });

    [Fact]
    public async Task Heatwave_NoOpenAlert_RaisesOneCriticalAlert_WithReadingAndSnapshot()
    {
        ObservationIs(41);
        _alerts.GetUnresolvedAsync(Arg.Any<CancellationToken>()).Returns([]);

        var result = await CreateService().EvaluateAsync(EvaluationTrigger.Simulation, 12, CancellationToken.None);

        Assert.Equal(EvaluationRunStatus.Succeeded, result.Run.Status);
        Assert.Equal(1, result.Run.AlertsRaised);
        var change = Assert.Single(result.Changes);
        Assert.Equal(new AlertChange(77, "KHI-02", ConditionFamily.Heat, AlertSeverity.Critical, AlertChangeType.Raised), change);
        await _alerts.Received(1).RaiseAsync(
            Arg.Is<Alert>(a => a.RoomId == 2 && a.Family == ConditionFamily.Heat && a.FirstReadingId == 501
                               && a.SnapshotJson.Contains("\"ruleCode\":\"HEAT_OBSERVED_ABOVE_LIMIT\"")
                               && a.SnapshotJson.Contains("\"limit\":34")),
            Arg.Is<AlertEvent>(e => e.EventType == AlertEventType.Raised && e.EvaluationRunId == 5),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Heatwave_AlertAlreadyOpen_OnlyRepeats_NoSecondAlert()
    {
        ObservationIs(41);
        _alerts.GetUnresolvedAsync(Arg.Any<CancellationToken>()).Returns([new Alert
        {
            Id = 77, RoomId = 2, Family = ConditionFamily.Heat, Severity = AlertSeverity.Critical, State = AlertState.Acknowledged
        }]);

        var result = await CreateService().EvaluateAsync(EvaluationTrigger.Simulation, 13, CancellationToken.None);

        Assert.Equal(1, result.Run.AlertsRepeated);
        await _alerts.DidNotReceiveWithAnyArgs().RaiseAsync(default!, default!, default);
        await _alerts.Received(1).RepeatAsync(77, 501, true, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BackToNormal_ThirdClearCheck_AutoResolves()
    {
        ObservationIs(20);
        _alerts.GetUnresolvedAsync(Arg.Any<CancellationToken>()).Returns([new Alert
        {
            Id = 77, RoomId = 2, Family = ConditionFamily.Heat, Severity = AlertSeverity.Critical,
            State = AlertState.Open, ConsecutiveClearChecks = 2
        }]);
        _alerts.AutoResolveAsync(77, ResolutionReason.ConditionCleared, Arg.Any<AlertEvent>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateService().EvaluateAsync(EvaluationTrigger.Simulation, 14, CancellationToken.None);

        Assert.Equal(1, result.Run.AlertsResolved);
        Assert.Contains(result.Changes, c => c.AlertId == 77 && c.Change == AlertChangeType.Resolved);
    }

    [Fact]
    public async Task LockHeld_RecordsSkippedRun_AndChangesNothing()
    {
        _lock.TryAcquireAsync(default!, default).ReturnsForAnyArgs((IAsyncDisposable?)null);

        var result = await CreateService().EvaluateAsync(EvaluationTrigger.Manual, null, CancellationToken.None);

        Assert.Equal(EvaluationRunStatus.Skipped, result.Run.Status);
        await _alerts.DidNotReceiveWithAnyArgs().GetUnresolvedAsync(default);
    }
}
