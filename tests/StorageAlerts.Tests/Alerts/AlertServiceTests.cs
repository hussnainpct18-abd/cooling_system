using Microsoft.Extensions.Options;
using NSubstitute;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Weather;

namespace StorageAlerts.Tests.Alerts;

/// <summary>Acknowledge / resolve rules of the service (validation and 409 mapping).</summary>
public class AlertServiceTests
{
    private readonly IAlertRepository _alerts = Substitute.For<IAlertRepository>();

    private AlertService CreateService() => new(_alerts, Substitute.For<IAlertEvaluationRunRepository>(),
        Substitute.For<IWeatherReadingRepository>(), new AlertQueryValidator(), new AcknowledgeAlertRequestValidator(),
        new ResolveAlertRequestValidator(), new EvaluationRunQueryValidator(), Options.Create(new AlertOptions()),
        TimeProvider.System);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Resolve_WithoutNote_Is400_AndTouchesNothing(string note)
    {
        var result = await CreateService().ResolveAsync(1, 3, new ResolveAlertRequest { Note = note }, CancellationToken.None);

        Assert.Equal(ResultStatus.ValidationFailed, result.Status);
        Assert.True(result.ValidationErrors.ContainsKey("Note"));
        await _alerts.DidNotReceiveWithAnyArgs().ResolveAsync(default, default, default!, default, default, default);
    }

    [Fact]
    public async Task Resolve_AlreadyResolved_Is409()
    {
        _alerts.ResolveAsync(1, 3, "Checked the unit", null, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(AlertActionOutcome.AlreadyResolved);

        var result = await CreateService().ResolveAsync(1, 3, new ResolveAlertRequest { Note = " Checked the unit " },
            CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Contains("already resolved", result.Error);
    }

    [Fact]
    public async Task Acknowledge_OldVersion_Is409()
    {
        _alerts.AcknowledgeAsync(1, 3, null, 4, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(AlertActionOutcome.VersionMismatch);

        var result = await CreateService().AcknowledgeAsync(1, 3, new AcknowledgeAlertRequest { ExpectedVersion = 4 },
            CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task Search_ServerTime_IsSlightlyEarlierThanNow_ForAPollingOverlap()
    {
        _alerts.SearchAsync(Arg.Any<AlertQuery>(), Arg.Any<CancellationToken>()).Returns(([], 0L));
        var before = DateTime.UtcNow;

        var result = await CreateService().SearchAsync(new AlertQuery(), CancellationToken.None);

        Assert.True(result.Value!.ServerTimeUtc <= before);
        Assert.True(result.Value.ServerTimeUtc >= before - AlertService.PollingOverlap - TimeSpan.FromSeconds(2));
    }
}
