using FluentValidation;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Products;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Stock;

public interface IStockService
{
    Task<ServiceResult<RoomStockResponse>> GetStockAsync(int roomId, DateTime? asOfUtc, Actor actor, CancellationToken ct);

    Task<ServiceResult<PagedResult<StockMovementResponse>>> GetMovementsAsync(int roomId, StockMovementQuery query,
        Actor actor, CancellationToken ct);

    Task<ServiceResult<RecordMovementResponse>> RecordAsync(int roomId, RecordMovementRequest request, Actor actor,
        CancellationToken ct);
}

/// <summary>
/// Stock use cases. Stock is NEVER edited: it is derived from the append-only movements
/// (SUM In - SUM Out), at "now" or at any past moment ("as of"). A movement is checked here
/// (room usable, product active, operator assigned) and, for Out, against the stock inside the
/// repository's transaction (so two people cannot both take the last box).
/// </summary>
public sealed class StockService : IStockService
{
    private readonly IStockRepository _stock;
    private readonly IProductRepository _products;
    private readonly RoomAccess _access;
    private readonly IValidator<RecordMovementRequest> _recordValidator;
    private readonly IValidator<StockMovementQuery> _queryValidator;
    private readonly TimeProvider _clock;

    public StockService(IStockRepository stock, IProductRepository products, RoomAccess access,
        IValidator<RecordMovementRequest> recordValidator, IValidator<StockMovementQuery> queryValidator,
        TimeProvider clock)
    {
        _stock = stock;
        _products = products;
        _access = access;
        _recordValidator = recordValidator;
        _queryValidator = queryValidator;
        _clock = clock;
    }

    public async Task<ServiceResult<RoomStockResponse>> GetStockAsync(int roomId, DateTime? asOfUtc, Actor actor,
        CancellationToken ct)
    {
        var access = await _access.GetAsync(roomId, actor, ct);
        if (!access.IsSuccess)
        {
            return ServiceResult<RoomStockResponse>.From(access);
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        var asOf = asOfUtc?.ToUniversalTime() ?? now;
        if (asOf > now)
        {
            return ServiceResult<RoomStockResponse>.Invalid(new Dictionary<string, string[]>
            {
                ["AsOfUtc"] = ["'As of' cannot be in the future."]
            });
        }

        var lines = await _stock.GetStockAsync(roomId, asOf, ct);
        return ServiceResult<RoomStockResponse>.Success(new RoomStockResponse(roomId, asOf, lines
            .Select(l => new StockItemResponse(l.ProductId, l.ProductName, l.Unit, l.Quantity, l.MinTempC, l.MaxTempC,
                l.MinHumidityPct, l.MaxHumidityPct, l.LastMovementAtUtc))
            .ToList()));
    }

    public async Task<ServiceResult<PagedResult<StockMovementResponse>>> GetMovementsAsync(int roomId,
        StockMovementQuery query, Actor actor, CancellationToken ct)
    {
        var validation = await _queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<PagedResult<StockMovementResponse>>.Invalid(validation.ToErrorDictionary());
        }

        var access = await _access.GetAsync(roomId, actor, ct);
        if (!access.IsSuccess)
        {
            return ServiceResult<PagedResult<StockMovementResponse>>.From(access);
        }

        var (items, total) = await _stock.GetMovementsAsync(roomId, query, ct);
        return ServiceResult<PagedResult<StockMovementResponse>>.Success(
            new PagedResult<StockMovementResponse>(items.Select(ToResponse).ToList(), query.Page, query.PageSize, total));
    }

    public async Task<ServiceResult<RecordMovementResponse>> RecordAsync(int roomId, RecordMovementRequest request,
        Actor actor, CancellationToken ct)
    {
        var validation = await _recordValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<RecordMovementResponse>.Invalid(validation.ToErrorDictionary());
        }

        var access = await _access.GetAsync(roomId, actor, ct);
        if (!access.IsSuccess)
        {
            return ServiceResult<RecordMovementResponse>.From(access);
        }

        var room = access.Value!.Room;
        if (!room.IsActive)
        {
            return ServiceResult<RecordMovementResponse>.BusinessRule($"Room {room.Code} is deactivated.");
        }

        // Goods may always be taken OUT (e.g. to empty a room for maintenance), but only an Active room
        // receives goods: a room that is not running cannot keep them safe.
        if (request.Direction == StockDirection.In && room.Status != RoomStatus.Active)
        {
            return ServiceResult<RecordMovementResponse>.BusinessRule(
                $"Room {room.Code} is {room.Status}: it cannot receive stock until it is Active again.");
        }

        var product = await _products.GetByIdAsync(request.ProductId, ct);
        if (product is null || (request.Direction == StockDirection.In && !product.IsActive))
        {
            return ServiceResult<RecordMovementResponse>.Invalid(new Dictionary<string, string[]>
            {
                [nameof(RecordMovementRequest.ProductId)] = ["This product does not exist or is deactivated."]
            });
        }

        var movement = new StockMovement
        {
            RoomId = roomId,
            ProductId = product.Id,
            Direction = request.Direction,
            Quantity = request.Quantity,
            Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim(),
            OccurredAtUtc = _clock.GetUtcNow().UtcDateTime,
            RecordedByUserId = actor.UserId
        };

        var result = await _stock.RecordAsync(movement, ct);
        if (!result.Accepted)
        {
            return ServiceResult<RecordMovementResponse>.BusinessRule(
                $"Only {Units.Q(result.QuantityBefore)} {product.Unit} of {product.Name} in room {room.Code}. " +
                $"You cannot take out {Units.Q(request.Quantity)} {product.Unit}: stock can never go below zero.");
        }

        var saved = (await _stock.GetMovementAsync(result.MovementId, ct))!;
        return ServiceResult<RecordMovementResponse>.Success(new RecordMovementResponse(ToResponse(saved), result.QuantityAfter));
    }

    private static StockMovementResponse ToResponse(MovementRecord r) => new(r.Movement.Id, r.Movement.RoomId,
        r.Movement.ProductId, r.ProductName, r.Unit, r.Movement.Direction, r.Movement.Quantity, r.Movement.Reference,
        r.Movement.OccurredAtUtc, r.Movement.RecordedByUserId, r.RecordedByName);
}
