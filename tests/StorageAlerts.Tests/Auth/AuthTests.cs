using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using NSubstitute;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Products;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Infrastructure.Auth;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Tests.Auth;

/// <summary>Login (AuthService), the JWT it issues, the password hasher and the idempotent demo seeder.</summary>
public class AuthTests
{
    private static readonly AspNetPasswordHasher Hasher = new();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ILocationRepository _locations = Substitute.For<ILocationRepository>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly IProductRepository _products = Substitute.For<IProductRepository>();

    private static JwtTokenIssuer CreateIssuer() => new(Options.Create(new JwtOptions
    {
        SigningKey = "test-signing-key-that-is-long-enough-123",
        ExpiryMinutes = 60
    }), TimeProvider.System);

    private AuthService CreateService() =>
        new(_users, Hasher, CreateIssuer(), new LoginRequestValidator(), NullLogger<AuthService>.Instance);

    private static User Operator(bool isActive = true) => new()
    {
        Id = 3, Username = "operator1", DisplayName = "Demo Room Operator 1",
        PasswordHash = Hasher.Hash("correct-password"), Role = UserRole.RoomOperator, IsActive = isActive
    };

    [Fact]
    public void PasswordHasher_VerifiesOnlyTheRightPassword_AndNeverStoresPlainText()
    {
        var hash = Hasher.Hash("secret-123");

        Assert.DoesNotContain("secret-123", hash);
        Assert.True(Hasher.Verify(hash, "secret-123"));
        Assert.False(Hasher.Verify(hash, "Secret-123"));
        Assert.NotEqual(hash, Hasher.Hash("secret-123")); // random salt: same password, different hash
    }

    [Fact]
    public async Task Login_CorrectPassword_ReturnsTokenWithRoleClaim()
    {
        _users.GetByUsernameAsync("operator1", Arg.Any<CancellationToken>()).Returns(Operator());

        var result = await CreateService().LoginAsync(
            new LoginRequest { Username = "operator1", Password = "correct-password" }, CancellationToken.None);

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("Bearer", result.Value!.TokenType);
        var token = new JsonWebToken(result.Value.AccessToken);
        Assert.Equal("RoomOperator", token.GetClaim("role").Value);
        Assert.Equal("3", token.Subject);
        Assert.InRange(result.Value.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(59), DateTime.UtcNow.AddMinutes(61));
    }

    [Theory]
    [InlineData("operator1", "wrong-password", true)]  // wrong password
    [InlineData("nobody", "correct-password", true)]   // unknown user
    [InlineData("operator1", "correct-password", false)] // disabled user
    public async Task Login_Failures_AllGiveTheSameUnauthorizedMessage(string username, string password, bool isActive)
    {
        _users.GetByUsernameAsync("operator1", Arg.Any<CancellationToken>()).Returns(Operator(isActive));

        var result = await CreateService().LoginAsync(
            new LoginRequest { Username = username, Password = password }, CancellationToken.None);

        Assert.Equal(ResultStatus.Unauthorized, result.Status);
        Assert.Equal(AuthService.InvalidCredentialsMessage, result.Error);
    }

    [Fact]
    public async Task Login_EmptyFields_IsValidationError()
    {
        var result = await CreateService().LoginAsync(new LoginRequest(), CancellationToken.None);

        Assert.Equal(ResultStatus.ValidationFailed, result.Status);
        Assert.Contains("Username", result.ValidationErrors.Keys);
        Assert.Contains("Password", result.ValidationErrors.Keys);
    }

    [Fact]
    public async Task DemoSeeder_IsIdempotent_CreatesOnlyMissingUsers()
    {
        // "admin" already exists, the other three do not.
        _users.GetByUsernameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => (string)call[0] == "admin" ? new User { Username = "admin" } : null);
        _locations.GetAllAsync(Arg.Any<CancellationToken>()).Returns([]); // no cities -> no demo rooms
        _products.NameExistsAsync(default!, default, default).ReturnsForAnyArgs(true); // demo products exist
        var seeder = new DemoDataSeeder(_users, _locations, _rooms, _products, Hasher,
            Options.Create(new SeedOptions { DemoData = true, DemoPassword = "demo-password-1" }),
            NullLogger<DemoDataSeeder>.Instance);

        var created = await seeder.SeedAsync(CancellationToken.None);

        Assert.Equal(3, created);
        await _users.DidNotReceive().CreateAsync(Arg.Is<User>(u => u.Username == "admin"), Arg.Any<CancellationToken>());
        await _users.Received(1).CreateAsync(
            Arg.Is<User>(u => u.Username == "operator1" && u.Role == UserRole.RoomOperator
                              && Hasher.Verify(u.PasswordHash, "demo-password-1")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DemoSeeder_Disabled_DoesNothing()
    {
        var seeder = new DemoDataSeeder(_users, _locations, _rooms, _products, Hasher, Options.Create(new SeedOptions { DemoData = false }),
            NullLogger<DemoDataSeeder>.Instance);

        Assert.Equal(0, await seeder.SeedAsync(CancellationToken.None));
        await _users.DidNotReceiveWithAnyArgs().CreateAsync(default!, default);
    }
}
