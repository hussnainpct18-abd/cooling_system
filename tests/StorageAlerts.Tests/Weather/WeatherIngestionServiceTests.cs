using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Tests.Weather;

/// <summary>WeatherIngestionService with a fake provider, fake repositories and a fake lock (no DB, no HTTP).</summary>
public class WeatherIngestionServiceTests
{
    private readonly ILocationRepository _locations = Substitute.For<ILocationRepository>();
    private readonly IWeatherProvider _provider = Substitute.For<IWeatherProvider>();
    private readonly IWeatherReadingRepository _readings = Substitute.For<IWeatherReadingRepository>();
    private readonly IWeatherFetchRunRepository _runs = Substitute.For<IWeatherFetchRunRepository>();
    private readonly IDistributedLock _lock = Substitute.For<IDistributedLock>();
    private readonly IAlertEvaluationService _evaluation = Substitute.For<IAlertEvaluationService>();

    private static readonly Location Karachi = new() { Id = 1, Name = "Karachi", Latitude = 24.86m, Longitude = 67.00m };
    private static readonly Location Lahore = new() { Id = 2, Name = "Lahore", Latitude = 31.55m, Longitude = 74.34m };
    private static readonly Location Quetta = new() { Id = 4, Name = "Quetta", Latitude = 30.18m, Longitude = 66.98m };

    private WeatherIngestionService CreateService() => new(
        _locations, _provider, _readings, _runs, _lock, _evaluation,
        Options.Create(new WeatherOptions { MaxParallelLocations = 2 }),
        NullLogger<WeatherIngestionService>.Instance);

    private static ProviderWeatherResult SomeWeather()
    {
        var now = DateTime.UtcNow;
        return new ProviderWeatherResult("fake",
            new ProviderReading(now, 20m, 50m),
            [new ProviderReading(now.AddHours(1), 21m, 49m), new ProviderReading(now.AddHours(2), 22m, 48m)]);
    }

    [Fact]
    public async Task OneLocationFails_OthersAreStillSaved_RunIsPartialFailure()
    {
        // Arrange: lock available, 3 locations, Quetta's provider call fails.
        _lock.TryAcquireAsync(default!, default).ReturnsForAnyArgs(Substitute.For<IAsyncDisposable>());
        _runs.CreateRunAsync(default!, default).ReturnsForAnyArgs(7L);
        _locations.GetAllAsync(Arg.Any<CancellationToken>()).Returns([Karachi, Lahore, Quetta]);
        _provider.GetWeatherAsync(Arg.Any<double>(), Arg.Any<double>(), Arg.Any<CancellationToken>())
            .Returns(call => (double)call[0] == (double)Quetta.Latitude
                ? Task.FromException<ProviderWeatherResult>(new WeatherProviderException("Open-Meteo returned HTTP 503.", 503))
                : Task.FromResult(SomeWeather()));
        _readings.AddReadingsAsync(default!, default)
            .ReturnsForAnyArgs(call => ((IReadOnlyList<WeatherReading>)call[0]).Count);

        // Act
        var summary = await CreateService().RunAsync(FetchTriggerType.Scheduled, CancellationToken.None);

        // Assert: the run
        Assert.Equal(7L, summary.RunId);
        Assert.Equal(FetchRunStatus.PartialFailure, summary.Status);
        Assert.Equal(3, summary.LocationsTotal);
        Assert.Equal(2, summary.LocationsSucceeded);
        Assert.Equal(1, summary.LocationsFailed);
        Assert.Equal(6, summary.ReadingsStored); // 2 locations x (1 observation + 2 forecasts)
        Assert.Contains("Quetta", summary.ErrorSummary);

        // Assert: Karachi and Lahore readings were saved, Quetta's were not.
        await _readings.Received(1).AddReadingsAsync(
            Arg.Is<IReadOnlyList<WeatherReading>>(r => r.All(x => x.LocationId == Karachi.Id && x.FetchRunId == 7)),
            Arg.Any<CancellationToken>());
        await _readings.Received(1).AddReadingsAsync(
            Arg.Is<IReadOnlyList<WeatherReading>>(r => r.All(x => x.LocationId == Lahore.Id)), Arg.Any<CancellationToken>());
        await _readings.DidNotReceive().AddReadingsAsync(
            Arg.Is<IReadOnlyList<WeatherReading>>(r => r.Any(x => x.LocationId == Quetta.Id)), Arg.Any<CancellationToken>());

        // Assert: one attempt row per location, the failed one with its HTTP status; run closed.
        await _runs.Received(3).AddAttemptAsync(Arg.Any<WeatherFetchAttempt>(), Arg.Any<CancellationToken>());
        await _runs.Received(1).AddAttemptAsync(
            Arg.Is<WeatherFetchAttempt>(a => a.LocationId == Quetta.Id && !a.Succeeded && a.HttpStatus == 503),
            Arg.Any<CancellationToken>());
        await _runs.Received(1).CompleteRunAsync(
            Arg.Is<WeatherFetchRun>(r => r.Status == FetchRunStatus.PartialFailure && r.FinishedAtUtc != null),
            Arg.Any<CancellationToken>());

        // Assert: the rule engine ran on this run's data.
        await _evaluation.Received(1).EvaluateAsync(EvaluationTrigger.AfterFetch, 7L, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LockNotAcquired_RunIsRecordedAsSkipped_ProviderNeverCalled()
    {
        _lock.TryAcquireAsync(default!, default).ReturnsForAnyArgs((IAsyncDisposable?)null);
        _runs.CreateRunAsync(default!, default).ReturnsForAnyArgs(8L);

        var summary = await CreateService().RunAsync(FetchTriggerType.Manual, CancellationToken.None);

        Assert.Equal(FetchRunStatus.Skipped, summary.Status);
        await _runs.Received(1).CreateRunAsync(
            Arg.Is<WeatherFetchRun>(r => r.Status == FetchRunStatus.Skipped && r.TriggerType == FetchTriggerType.Manual),
            Arg.Any<CancellationToken>());
        await _provider.DidNotReceiveWithAnyArgs().GetWeatherAsync(default, default, default);
        await _locations.DidNotReceiveWithAnyArgs().GetAllAsync(default);
    }
}
