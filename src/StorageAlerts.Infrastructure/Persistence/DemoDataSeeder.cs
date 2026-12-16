using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Auth;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Infrastructure.Persistence;

/// <summary>The "Seed" section. Off by default; appsettings.Development.json turns it on.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>Create the demo users after migrations.</summary>
    public bool DemoData { get; set; }

    /// <summary>Password given to every demo user. Development only; documented in the README.</summary>
    public string DemoPassword { get; set; } = string.Empty;
}

/// <summary>
/// Creates one demo user per role, so the frontend and Swagger can be demonstrated.
/// IDEMPOTENT: a user is only created when its username does not exist yet, so running it on every
/// startup never creates anything twice. Passwords go through the SAME IPasswordHasher as login.
/// Locations are seeded by SQL script 0002. Rooms, products, stock and alerts do not exist yet.
/// </summary>
public sealed class DemoDataSeeder
{
    private static readonly (string Username, string DisplayName, UserRole Role)[] DemoUsers =
    [
        ("admin", "Demo Administrator", UserRole.Administrator),
        ("manager", "Demo Regional Manager", UserRole.RegionalManager),
        ("operator1", "Demo Room Operator 1", UserRole.RoomOperator),
        ("operator2", "Demo Room Operator 2", UserRole.RoomOperator)
    ];

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly SeedOptions _options;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(IUserRepository users, IPasswordHasher hasher, IOptions<SeedOptions> options,
        ILogger<DemoDataSeeder> logger)
    {
        _users = users;
        _hasher = hasher;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Returns how many users were created (0 on every run after the first).</summary>
    public async Task<int> SeedAsync(CancellationToken ct)
    {
        if (!_options.DemoData)
        {
            return 0;
        }

        if (_options.DemoPassword.Length < 8)
        {
            throw new InvalidOperationException("Seed:DemoPassword must be at least 8 characters when Seed:DemoData is true.");
        }

        var created = 0;
        foreach (var (username, displayName, role) in DemoUsers)
        {
            if (await _users.GetByUsernameAsync(username, ct) is not null)
            {
                continue; // natural key already there: nothing to do
            }

            await _users.CreateAsync(new User
            {
                Username = username,
                DisplayName = displayName,
                PasswordHash = _hasher.Hash(_options.DemoPassword),
                Role = role,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            }, ct);
            created++;
        }

        _logger.LogInformation("Demo data: {Created} user(s) created, {Existing} already existed.",
            created, DemoUsers.Length - created);
        return created;
    }
}
