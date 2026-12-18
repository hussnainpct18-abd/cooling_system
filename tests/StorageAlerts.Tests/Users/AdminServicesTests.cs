using NSubstitute;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Application.Users;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Tests.TestData;

namespace StorageAlerts.Tests.Users;

/// <summary>The Administrator screens: users and alert rule settings.</summary>
public class AdminServicesTests
{
    private static readonly Actor Admin = new(1, UserRole.Administrator);

    [Fact]
    public async Task Admin_CannotDeactivateThemselves()
    {
        var users = Substitute.For<IUserRepository>();
        users.GetByIdAsync(1, Arg.Any<CancellationToken>())
            .Returns(new User { Id = 1, Username = "admin", Role = UserRole.Administrator, IsActive = true });
        var service = new UserService(users, Substitute.For<IRoomRepository>(), Substitute.For<IPasswordHasher>(),
            new CreateUserRequestValidator(), new UpdateUserRequestValidator(), new ResetPasswordRequestValidator(),
            TimeProvider.System);

        var result = await service.UpdateAsync(1,
            new UpdateUserRequest { DisplayName = "Admin", Role = UserRole.Administrator, IsActive = false }, Admin,
            CancellationToken.None);

        Assert.Equal(ResultStatus.BusinessRuleViolated, result.Status);
        await users.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task CreateUser_WeakPassword_IsRefused()
    {
        var service = new UserService(Substitute.For<IUserRepository>(), Substitute.For<IRoomRepository>(),
            Substitute.For<IPasswordHasher>(), new CreateUserRequestValidator(), new UpdateUserRequestValidator(),
            new ResetPasswordRequestValidator(), TimeProvider.System);

        var result = await service.CreateAsync(new CreateUserRequest
        {
            Username = "operator3", DisplayName = "Operator 3", Role = UserRole.RoomOperator, Password = "short"
        }, CancellationToken.None);

        Assert.Equal(ResultStatus.ValidationFailed, result.Status);
        Assert.Contains("Password", result.ValidationErrors.Keys);
    }

    [Theory]
    [InlineData(AlertRules.HeatAbove, 2.0, null)]  // this rule has no margin
    [InlineData(AlertRules.HeatNear, null, 24)]    // not a forecast rule: no lookahead
    [InlineData(AlertRules.HeatForecast, null, null)] // a forecast rule needs a lookahead
    public async Task AlertRule_SettingsMustFitTheRule(string code, double? margin, int? lookahead)
    {
        var repo = Substitute.For<IAlertRuleRepository>();
        repo.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(TestRules.Default().Values.Select(r => (r, (string?)null)).ToList());
        var service = new AlertRuleService(repo, new UpdateAlertRuleRequestValidator(), TimeProvider.System);

        var result = await service.UpdateAsync(code, new UpdateAlertRuleRequest
        {
            Severity = AlertSeverity.Warning, Margin = (decimal?)margin, LookaheadHours = lookahead
        }, Admin, CancellationToken.None);

        Assert.Equal(ResultStatus.ValidationFailed, result.Status);
        await repo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }
}
