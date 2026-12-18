using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Products;
using StorageAlerts.Application.Rooms;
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
/// Creates one demo user per role and a few demo rooms per seeded city, so the frontend, Swagger and the
/// rule engine can be demonstrated. IDEMPOTENT: a user/room is only created when its username/code does
/// not exist yet, so running it on every startup never creates anything twice. Passwords go through the
/// SAME IPasswordHasher as login. Locations are seeded by SQL script 0002. Three demo products are added
/// (by name) and operator1 is assigned to the two Karachi rooms when it has no rooms yet. Stock and
/// alerts are never seeded: stock comes only from recorded movements, alerts only from the rule engine.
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

    /// <summary>
    /// Demo rooms: (city, code, name, min °C, max °C, max humidity %, cooling capacity °C). The temperatures
    /// and humidity become the room's first requirement. Heat limit = max + cooling capacity, e.g.
    /// KHI-02: -18 + 52 = 34 °C outside. Heating capacity is 5 °C (cold limit = min - 5), as in script 0012.
    /// </summary>
    private static readonly (string City, string Code, string Name, decimal Min, decimal Max, decimal Humidity,
        decimal Capacity)[] DemoRooms =
    [
        ("Karachi", "KHI-01", "Chilled dairy", 2m, 8m, 85m, 30m),
        ("Karachi", "KHI-02", "Frozen", -25m, -18m, 90m, 52m),
        ("Lahore", "LHE-01", "Dry goods", 10m, 25m, 80m, 20m),
        ("Islamabad", "ISB-01", "Chilled produce", 2m, 6m, 90m, 30m),
        ("Quetta", "QTA-01", "Frozen", -25m, -18m, 90m, 45m)
    ];

    private const decimal DemoHeatingCapacityC = 5m;

    /// <summary>Demo products: (name, unit, min °C, max °C, min humidity %, max humidity %).</summary>
    private static readonly (string Name, string Unit, decimal Min, decimal Max, decimal MinHumidity,
        decimal MaxHumidity)[] DemoProducts =
    [
        ("Milk", "litre", 2m, 8m, 0m, 100m),
        ("Frozen chicken", "kg", -25m, -18m, 0m, 100m),
        ("Bananas", "kg", 13m, 15m, 85m, 95m)
    ];

    /// <summary>Demo assignment: operator1 works in the Karachi rooms. operator2 has none on purpose.</summary>
    private static readonly (string Username, string[] RoomCodes) DemoAssignment = ("operator1", ["KHI-01", "KHI-02"]);

    private readonly IUserRepository _users;
    private readonly ILocationRepository _locations;
    private readonly IRoomRepository _rooms;
    private readonly IProductRepository _products;
    private readonly IPasswordHasher _hasher;
    private readonly SeedOptions _options;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(IUserRepository users, ILocationRepository locations, IRoomRepository rooms,
        IProductRepository products, IPasswordHasher hasher, IOptions<SeedOptions> options, ILogger<DemoDataSeeder> logger)
    {
        _users = users;
        _locations = locations;
        _rooms = rooms;
        _products = products;
        _hasher = hasher;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Returns how many users + rooms + products were created (0 on every run after the first).</summary>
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
        created += await SeedRoomsAsync(ct);
        created += await SeedProductsAsync(ct);
        await SeedAssignmentAsync(ct);
        return created;
    }

    private async Task<int> SeedRoomsAsync(CancellationToken ct)
    {
        var cities = (await _locations.GetAllAsync(ct)).ToDictionary(l => l.Name, l => l.Id);
        var created = 0;
        foreach (var room in DemoRooms)
        {
            // Skip when the code exists, or when the city was renamed/deleted by an administrator.
            if (!cities.TryGetValue(room.City, out var locationId) || await _rooms.GetByCodeAsync(room.Code, ct) is not null)
            {
                continue;
            }

            var now = DateTime.UtcNow;
            await _rooms.CreateAsync(new Room
            {
                LocationId = locationId,
                Code = room.Code,
                Name = room.Name,
                Status = RoomStatus.Active,
                CoolingCapacityC = room.Capacity,
                HeatingCapacityC = DemoHeatingCapacityC,
                DehumidifyCapacityPct = 0m,
                IsActive = true,
                CreatedAtUtc = now
            }, new RoomRequirement
            {
                EffectiveFromUtc = now,
                MinTempC = room.Min,
                MaxTempC = room.Max,
                MinHumidityPct = 0m,
                MaxHumidityPct = room.Humidity,
                CreatedAtUtc = now
            }, ct);
            created++;
        }

        _logger.LogInformation("Demo data: {Created} room(s) created.", created);
        return created;
    }

    private async Task<int> SeedProductsAsync(CancellationToken ct)
    {
        var created = 0;
        foreach (var product in DemoProducts)
        {
            if (await _products.NameExistsAsync(product.Name, null, ct))
            {
                continue;
            }

            await _products.CreateAsync(new Product
            {
                Name = product.Name,
                Unit = product.Unit,
                MinTempC = product.Min,
                MaxTempC = product.Max,
                MinHumidityPct = product.MinHumidity,
                MaxHumidityPct = product.MaxHumidity,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            }, ct);
            created++;
        }

        _logger.LogInformation("Demo data: {Created} product(s) created.", created);
        return created;
    }

    /// <summary>Only when the operator has no rooms: an administrator's later choice is never overwritten.</summary>
    private async Task SeedAssignmentAsync(CancellationToken ct)
    {
        var user = await _users.GetByUsernameAsync(DemoAssignment.Username, ct);
        if (user is null || (await _users.GetAssignedRoomIdsAsync(user.Id, ct)).Count > 0)
        {
            return;
        }

        var roomIds = new List<int>();
        foreach (var code in DemoAssignment.RoomCodes)
        {
            if (await _rooms.GetByCodeAsync(code, ct) is { } room)
            {
                roomIds.Add(room.Id);
            }
        }

        if (roomIds.Count > 0)
        {
            await _users.ReplaceAssignmentsAsync(user.Id, roomIds, ct);
            _logger.LogInformation("Demo data: {User} assigned to {Count} room(s).", DemoAssignment.Username, roomIds.Count);
        }
    }
}
