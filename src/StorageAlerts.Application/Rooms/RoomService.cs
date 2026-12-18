using FluentValidation;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Application.Products;
using StorageAlerts.Application.Stock;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Rooms;

public interface IRoomService
{
    Task<ServiceResult<IReadOnlyList<RoomResponse>>> SearchAsync(RoomQuery query, Actor actor, CancellationToken ct);
    Task<ServiceResult<RoomResponse>> GetAsync(int id, Actor actor, CancellationToken ct);
    Task<ServiceResult<RoomResponse>> CreateAsync(CreateRoomRequest request, Actor actor, CancellationToken ct);
    Task<ServiceResult<RoomResponse>> UpdateAsync(int id, UpdateRoomRequest request, Actor actor, CancellationToken ct);
    Task<ServiceResult<RoomStatusChangeResponse>> ChangeStatusAsync(int id, ChangeRoomStatusRequest request, Actor actor,
        CancellationToken ct);
    Task<ServiceResult<RoomStatusChangeResponse>> DeactivateAsync(int id, Actor actor, CancellationToken ct);
    Task<ServiceResult<IReadOnlyList<RequirementResponse>>> GetRequirementsAsync(int id, Actor actor, CancellationToken ct);
    Task<ServiceResult<RequirementResponse>> AddRequirementAsync(int id, CreateRequirementRequest request, Actor actor,
        CancellationToken ct);
    Task<ServiceResult<RoomConditionsResponse>> GetConditionsAsync(int id, int? withProductId, Actor actor,
        CancellationToken ct);
}

/// <summary>
/// Room use cases: list and detail (with the effective range and outside limits), create / edit (Administrator),
/// status change and deactivation (which resolve the room's open alerts), the requirement history, and the
/// "conditions" calculation the room page shows. The calculation itself is <see cref="RoomConditions"/>,
/// shared with the rule engine, so the API and the engine always agree.
/// </summary>
public sealed class RoomService : IRoomService
{
    /// <summary>The "next risk" window on the room page.</summary>
    public const int NextRiskHours = 48;

    /// <summary>A new requirement may not start in the past (a small grace for slow forms / clocks).</summary>
    private static readonly TimeSpan PastGrace = TimeSpan.FromMinutes(5);

    private readonly IRoomRepository _rooms;
    private readonly IRoomRequirementRepository _requirements;
    private readonly IStockRepository _stock;
    private readonly IProductRepository _products;
    private readonly ILocationRepository _locations;
    private readonly IWeatherReadingRepository _readings;
    private readonly IWeatherFetchRunRepository _fetchRuns;
    private readonly IDistributedLock _lock;
    private readonly RoomAccess _access;
    private readonly IValidator<RoomQuery> _queryValidator;
    private readonly IValidator<CreateRoomRequest> _createValidator;
    private readonly IValidator<UpdateRoomRequest> _updateValidator;
    private readonly IValidator<ChangeRoomStatusRequest> _statusValidator;
    private readonly IValidator<CreateRequirementRequest> _requirementValidator;
    private readonly WeatherOptions _weatherOptions;
    private readonly TimeProvider _clock;

    public RoomService(
        IRoomRepository rooms,
        IRoomRequirementRepository requirements,
        IStockRepository stock,
        IProductRepository products,
        ILocationRepository locations,
        IWeatherReadingRepository readings,
        IWeatherFetchRunRepository fetchRuns,
        IDistributedLock distributedLock,
        RoomAccess access,
        IValidator<RoomQuery> queryValidator,
        IValidator<CreateRoomRequest> createValidator,
        IValidator<UpdateRoomRequest> updateValidator,
        IValidator<ChangeRoomStatusRequest> statusValidator,
        IValidator<CreateRequirementRequest> requirementValidator,
        IOptions<WeatherOptions> weatherOptions,
        TimeProvider clock)
    {
        _rooms = rooms;
        _requirements = requirements;
        _stock = stock;
        _products = products;
        _locations = locations;
        _readings = readings;
        _fetchRuns = fetchRuns;
        _lock = distributedLock;
        _access = access;
        _queryValidator = queryValidator;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _statusValidator = statusValidator;
        _requirementValidator = requirementValidator;
        _weatherOptions = weatherOptions.Value;
        _clock = clock;
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    // ---------- list / detail ----------

    public async Task<ServiceResult<IReadOnlyList<RoomResponse>>> SearchAsync(RoomQuery query, Actor actor,
        CancellationToken ct)
    {
        var validation = await _queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<IReadOnlyList<RoomResponse>>.Invalid(validation.ToErrorDictionary());
        }

        var visible = await _access.VisibleRoomIdsAsync(actor, ct);
        var rooms = await _rooms.SearchAsync(query, visible, ct);

        // Two queries for ALL rooms instead of two per room.
        var now = Now;
        var requirements = await _requirements.GetCurrentForAllAsync(now, ct);
        var stock = (await _stock.GetStockAsync(null, now, ct)).ToLookup(s => s.RoomId);

        IReadOnlyList<RoomResponse> result = rooms
            .Select(r => ToResponse(r, requirements.GetValueOrDefault(r.Room.Id), stock[r.Room.Id]))
            .ToList();
        return ServiceResult<IReadOnlyList<RoomResponse>>.Success(result);
    }

    public async Task<ServiceResult<RoomResponse>> GetAsync(int id, Actor actor, CancellationToken ct)
    {
        var access = await _access.GetAsync(id, actor, ct);
        if (!access.IsSuccess)
        {
            return ServiceResult<RoomResponse>.From(access);
        }

        return ServiceResult<RoomResponse>.Success(await ToResponseAsync(access.Value!, ct));
    }

    // ---------- create / edit (Administrator, checked by the controller) ----------

    public async Task<ServiceResult<RoomResponse>> CreateAsync(CreateRoomRequest request, Actor actor,
        CancellationToken ct)
    {
        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<RoomResponse>.Invalid(validation.ToErrorDictionary());
        }

        if (await _locations.GetByIdAsync(request.LocationId, ct) is null)
        {
            return UnknownLocation<RoomResponse>();
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _rooms.GetByCodeAsync(code, ct) is not null)
        {
            return ServiceResult<RoomResponse>.Conflict(DuplicateCode(code));
        }

        var now = Now;
        var room = new Room
        {
            LocationId = request.LocationId,
            Code = code,
            Name = request.Name.Trim(),
            Status = RoomStatus.Active,
            StorageCapacity = request.StorageCapacity,
            CapacityUnit = request.StorageCapacity is null ? null : request.CapacityUnit?.Trim(),
            CoolingCapacityC = request.CoolingCapacityC,
            HeatingCapacityC = request.HeatingCapacityC,
            DehumidifyCapacityPct = request.DehumidifyCapacityPct,
            IsActive = true,
            CreatedAtUtc = now
        };
        var firstRequirement = new RoomRequirement
        {
            EffectiveFromUtc = now,
            MinTempC = request.MinTempC,
            MaxTempC = request.MaxTempC,
            MinHumidityPct = request.MinHumidityPct,
            MaxHumidityPct = request.MaxHumidityPct,
            CreatedByUserId = actor.UserId,
            CreatedAtUtc = now
        };

        try
        {
            room.Id = await _rooms.CreateAsync(room, firstRequirement, ct);
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<RoomResponse>.Conflict(DuplicateCode(code));
        }

        return ServiceResult<RoomResponse>.Success(await ToResponseAsync((await _rooms.GetAsync(room.Id, ct))!, ct));
    }

    public async Task<ServiceResult<RoomResponse>> UpdateAsync(int id, UpdateRoomRequest request, Actor actor,
        CancellationToken ct)
    {
        var validation = await _updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<RoomResponse>.Invalid(validation.ToErrorDictionary());
        }

        var existing = await _rooms.GetAsync(id, ct);
        if (existing is null || !existing.Room.IsActive)
        {
            return ServiceResult<RoomResponse>.NotFound($"Room with id {id} was not found.");
        }

        if (await _locations.GetByIdAsync(request.LocationId, ct) is null)
        {
            return UnknownLocation<RoomResponse>();
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _rooms.GetByCodeAsync(code, ct) is { } other && other.Id != id)
        {
            return ServiceResult<RoomResponse>.Conflict(DuplicateCode(code));
        }

        var room = existing.Room;
        room.LocationId = request.LocationId;
        room.Code = code;
        room.Name = request.Name.Trim();
        room.StorageCapacity = request.StorageCapacity;
        room.CapacityUnit = request.StorageCapacity is null ? null : request.CapacityUnit?.Trim();
        room.CoolingCapacityC = request.CoolingCapacityC;
        room.HeatingCapacityC = request.HeatingCapacityC;
        room.DehumidifyCapacityPct = request.DehumidifyCapacityPct;
        room.UpdatedAtUtc = Now;

        try
        {
            await _rooms.UpdateAsync(room, ct);
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<RoomResponse>.Conflict(DuplicateCode(code));
        }

        return ServiceResult<RoomResponse>.Success(await ToResponseAsync((await _rooms.GetAsync(id, ct))!, ct));
    }

    // ---------- status / deactivation ----------

    public async Task<ServiceResult<RoomStatusChangeResponse>> ChangeStatusAsync(int id, ChangeRoomStatusRequest request,
        Actor actor, CancellationToken ct)
    {
        var validation = await _statusValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<RoomStatusChangeResponse>.Invalid(validation.ToErrorDictionary());
        }

        var existing = await _rooms.GetAsync(id, ct);
        if (existing is null || !existing.Room.IsActive)
        {
            return ServiceResult<RoomStatusChangeResponse>.NotFound($"Room with id {id} was not found.");
        }

        var note = string.IsNullOrWhiteSpace(request.Note)
            ? $"Room {existing.Room.Code} set to {request.Status}: no longer evaluated."
            : $"Room {existing.Room.Code} set to {request.Status}: {request.Note.Trim()}";
        return await ApplyStatusAsync(existing.Room, request.Status, isActive: true, note, actor, ct);
    }

    public async Task<ServiceResult<RoomStatusChangeResponse>> DeactivateAsync(int id, Actor actor, CancellationToken ct)
    {
        var existing = await _rooms.GetAsync(id, ct);
        if (existing is null || !existing.Room.IsActive)
        {
            return ServiceResult<RoomStatusChangeResponse>.NotFound($"Room with id {id} was not found.");
        }

        var stock = await _stock.GetStockAsync(id, Now, ct);
        if (stock.Count > 0)
        {
            return ServiceResult<RoomStatusChangeResponse>.Conflict(
                $"Room {existing.Room.Code} still holds {stock.Count} product(s). Record their stock OUT first.");
        }

        return await ApplyStatusAsync(existing.Room, existing.Room.Status, isActive: false,
            $"Room {existing.Room.Code} was deactivated.", actor, ct);
    }

    /// <summary>
    /// Takes the rule engine's lock first, so an evaluation running at the same moment cannot re-raise an
    /// alert for this room right after we resolved it.
    /// </summary>
    private async Task<ServiceResult<RoomStatusChangeResponse>> ApplyStatusAsync(Room room, RoomStatus status,
        bool isActive, string note, Actor actor, CancellationToken ct)
    {
        await using var engineLock = await _lock.TryAcquireAsync(AlertEvaluationService.LockName, ct);
        if (engineLock is null)
        {
            return ServiceResult<RoomStatusChangeResponse>.Conflict(
                "The rule engine is running right now. Try again in a few seconds.");
        }

        var resolved = await _rooms.ChangeStatusAsync(room.Id, status, isActive, actor.UserId, note, Now, ct);
        var updated = (await _rooms.GetAsync(room.Id, ct))!;
        return ServiceResult<RoomStatusChangeResponse>.Success(
            new RoomStatusChangeResponse(await ToResponseAsync(updated, ct), resolved));
    }

    // ---------- requirements ----------

    public async Task<ServiceResult<IReadOnlyList<RequirementResponse>>> GetRequirementsAsync(int id, Actor actor,
        CancellationToken ct)
    {
        var access = await _access.GetAsync(id, actor, ct);
        if (!access.IsSuccess)
        {
            return ServiceResult<IReadOnlyList<RequirementResponse>>.From(access);
        }

        var history = await _requirements.GetHistoryAsync(id, ct);
        var now = Now;
        var currentId = history.FirstOrDefault(h => h.Requirement.EffectiveFromUtc <= now)?.Requirement.Id;
        IReadOnlyList<RequirementResponse> result = history.Select(h => ToResponse(h, currentId, now)).ToList();
        return ServiceResult<IReadOnlyList<RequirementResponse>>.Success(result);
    }

    public async Task<ServiceResult<RequirementResponse>> AddRequirementAsync(int id, CreateRequirementRequest request,
        Actor actor, CancellationToken ct)
    {
        var validation = await _requirementValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<RequirementResponse>.Invalid(validation.ToErrorDictionary());
        }

        var room = await _rooms.GetAsync(id, ct);
        if (room is null || !room.Room.IsActive)
        {
            return ServiceResult<RequirementResponse>.NotFound($"Room with id {id} was not found.");
        }

        var now = Now;
        var effectiveFrom = request.EffectiveFromUtc?.ToUniversalTime() ?? now;
        if (effectiveFrom < now - PastGrace)
        {
            return ServiceResult<RequirementResponse>.Invalid(new Dictionary<string, string[]>
            {
                [nameof(CreateRequirementRequest.EffectiveFromUtc)] =
                    ["A requirement cannot start in the past: history is never rewritten. Choose now or a later time."]
            });
        }

        var requirement = new RoomRequirement
        {
            RoomId = id,
            EffectiveFromUtc = effectiveFrom,
            MinTempC = request.MinTempC,
            MaxTempC = request.MaxTempC,
            MinHumidityPct = request.MinHumidityPct,
            MaxHumidityPct = request.MaxHumidityPct,
            CreatedByUserId = actor.UserId,
            CreatedAtUtc = now
        };

        try
        {
            requirement.Id = await _requirements.AddAsync(requirement, ct);
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<RequirementResponse>.Conflict(
                "This room already has a requirement starting at exactly that time. Choose another time.");
        }

        var saved = (await _requirements.GetHistoryAsync(id, ct)).First(h => h.Requirement.Id == requirement.Id);
        var currentId = (await _requirements.GetCurrentAsync(id, now, ct))?.Requirement.Id;
        return ServiceResult<RequirementResponse>.Success(ToResponse(saved, currentId, now));
    }

    // ---------- conditions (effective range, outside limits, next risk) ----------

    public async Task<ServiceResult<RoomConditionsResponse>> GetConditionsAsync(int id, int? withProductId, Actor actor,
        CancellationToken ct)
    {
        var access = await _access.GetAsync(id, actor, ct);
        if (!access.IsSuccess)
        {
            return ServiceResult<RoomConditionsResponse>.From(access);
        }

        var room = access.Value!.Room;
        var now = Now;
        var current = await _requirements.GetCurrentAsync(id, now, ct);
        if (current is null)
        {
            return ServiceResult<RoomConditionsResponse>.NotFound($"Room {room.Code} has no requirement yet.");
        }

        var products = (await _stock.GetStockAsync(id, now, ct)).Select(ToStocked).ToList();

        // Preview: "what if this product were in the room too?" Same calculation, one product more.
        StockedProduct? preview = null;
        if (withProductId is { } productId)
        {
            var product = await _products.GetByIdAsync(productId, ct);
            if (product is null || !product.IsActive)
            {
                return ServiceResult<RoomConditionsResponse>.NotFound($"Product with id {productId} was not found.");
            }

            preview = new StockedProduct(product.Id, product.Name, product.MinTempC, product.MaxTempC,
                product.MinHumidityPct, product.MaxHumidityPct);
            if (products.All(p => p.ProductId != productId))
            {
                products.Add(preview);
            }
        }

        var c = RoomConditions.Calculate(room, current.Requirement, products);

        var lastFetch = await _fetchRuns.GetLastSuccessfulFetchAsync(room.LocationId, ct);
        var isStale = lastFetch is null || (now - lastFetch.Value).TotalMinutes > _weatherOptions.StaleAfterMinutes;
        var startOfHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);
        var forecast = (await _readings.GetLatestForecastAsync(room.LocationId, startOfHour, ct))
            .Where(f => f.ValidAtUtc <= now.AddHours(NextRiskHours))
            .ToList();

        return ServiceResult<RoomConditionsResponse>.Success(new RoomConditionsResponse(
            id, now, ToResponse(current, current.Requirement.Id, now),
            c.MinTemp, c.MaxTemp, c.MinHumidity, c.MaxHumidity, c.StricterProducts, c.Conflicts,
            c.HeatLimitC, c.ColdLimitC, c.HumidityLimitPct, c.HeatFormula, c.ColdFormula, c.HumidityFormula,
            NextRiskHours, isStale ? [] : RoomConditions.NextRisk(c, forecast), isStale, preview));
    }

    // ---------- helpers ----------

    private async Task<RoomResponse> ToResponseAsync(RoomRecord record, CancellationToken ct)
    {
        var now = Now;
        var requirement = await _requirements.GetCurrentAsync(record.Room.Id, now, ct);
        var stock = await _stock.GetStockAsync(record.Room.Id, now, ct);
        return ToResponse(record, requirement?.Requirement, stock);
    }

    private static RoomResponse ToResponse(RoomRecord r, RoomRequirement? requirement, IEnumerable<StockLine> stock)
    {
        var room = r.Room;
        EffectiveConditions? c = requirement is null
            ? null
            : RoomConditions.Calculate(room, requirement, stock.Select(ToStocked));

        return new RoomResponse(room.Id, room.LocationId, r.LocationName, r.TimeZone, room.Code, room.Name,
            room.Status, room.IsActive, room.StorageCapacity, room.CapacityUnit, room.CoolingCapacityC,
            room.HeatingCapacityC, room.DehumidifyCapacityPct,
            c is null
                ? null
                : new EffectiveRangeResponse(c.MinTemp.Value, c.MaxTemp.Value, c.MinHumidity.Value,
                    c.MaxHumidity.Value, c.Conflicts.Count > 0),
            c?.HeatLimitC, c?.ColdLimitC, c?.HumidityLimitPct, r.OpenCritical, r.OpenWarning,
            room.CreatedAtUtc, room.UpdatedAtUtc);
    }

    public static StockedProduct ToStocked(StockLine s) =>
        new(s.ProductId, s.ProductName, s.MinTempC, s.MaxTempC, s.MinHumidityPct, s.MaxHumidityPct);

    private static RequirementResponse ToResponse(RequirementRecord h, int? currentId, DateTime now)
    {
        var r = h.Requirement;
        var period = r.Id == currentId ? RequirementPeriod.Current
            : r.EffectiveFromUtc > now ? RequirementPeriod.Upcoming
            : RequirementPeriod.Past;
        return new RequirementResponse(r.Id, r.RoomId, r.EffectiveFromUtc, r.MinTempC, r.MaxTempC, r.MinHumidityPct,
            r.MaxHumidityPct, period, h.CreatedByName, r.CreatedAtUtc);
    }

    private static ServiceResult<T> UnknownLocation<T>() => ServiceResult<T>.Invalid(new Dictionary<string, string[]>
    {
        ["LocationId"] = ["This location does not exist or is deactivated."]
    });

    private static string DuplicateCode(string code) => $"A room with code '{code}' already exists (it may be deactivated).";
}
