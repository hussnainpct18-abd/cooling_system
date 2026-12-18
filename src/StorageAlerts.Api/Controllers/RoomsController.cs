using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Application.Stock;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// Cold storage rooms, their requirement history, conditions and stock. Reading needs any logged-in user
/// (a Room operator only sees the rooms assigned to them: the services check that and answer 403).
/// Creating, editing, status changes and new requirements need an Administrator. Any role may record a
/// stock movement in a room they can see.
/// </summary>
[Route("api/rooms")]
public class RoomsController : ApiControllerBase
{
    private const string Admin = nameof(UserRole.Administrator);

    private readonly IRoomService _rooms;
    private readonly IStockService _stock;

    public RoomsController(IRoomService rooms, IStockService stock)
    {
        _rooms = rooms;
        _stock = stock;
    }

    /// <summary>Rooms with their effective range, outside limits and open alert counts, ordered by code.</summary>
    /// <response code="200">The rooms (may be empty).</response>
    /// <response code="400">A filter value is invalid.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<RoomResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<RoomResponse>>> Search([FromQuery] RoomQuery query,
        CancellationToken cancellationToken) =>
        Respond(await _rooms.SearchAsync(query, CurrentActor, cancellationToken));

    /// <summary>One room.</summary>
    /// <response code="200">The room.</response>
    /// <response code="403">A Room operator who is not assigned to this room.</response>
    /// <response code="404">No room has this id.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(RoomResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomResponse>> Get(int id, CancellationToken cancellationToken) =>
        Respond(await _rooms.GetAsync(id, CurrentActor, cancellationToken));

    /// <summary>Creates a room together with its first requirement. Administrator only.</summary>
    /// <response code="201">Created.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="409">Another room already has this code.</response>
    [HttpPost]
    [Authorize(Roles = Admin)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(RoomResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomResponse>> Create(CreateRoomRequest request, CancellationToken cancellationToken)
    {
        var result = await _rooms.CreateAsync(request, CurrentActor, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : ToProblem(result);
    }

    /// <summary>Edits a room's name, code, location and capacities (not its requirement). Administrator only.</summary>
    /// <response code="200">The updated room.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="404">No room has this id.</response>
    /// <response code="409">Another room already has this code.</response>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Admin)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(RoomResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomResponse>> Update(int id, UpdateRoomRequest request,
        CancellationToken cancellationToken) =>
        Respond(await _rooms.UpdateAsync(id, request, CurrentActor, cancellationToken));

    /// <summary>
    /// Sets the room to Active, Maintenance or Offline. Leaving Active resolves the room's open alerts
    /// (reason RoomNotOperational) and the rule engine skips the room until it is Active again.
    /// Administrator only.
    /// </summary>
    /// <response code="200">The room and how many alerts were resolved.</response>
    /// <response code="404">No room has this id.</response>
    /// <response code="409">The rule engine is running right now; try again in a moment.</response>
    [HttpPut("{id:int}/status")]
    [Authorize(Roles = Admin)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(RoomStatusChangeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomStatusChangeResponse>> ChangeStatus(int id, ChangeRoomStatusRequest request,
        CancellationToken cancellationToken) =>
        Respond(await _rooms.ChangeStatusAsync(id, request, CurrentActor, cancellationToken));

    /// <summary>Deactivates an empty room (soft delete) and resolves its open alerts. Administrator only.</summary>
    /// <response code="200">The room and how many alerts were resolved.</response>
    /// <response code="404">No room has this id.</response>
    /// <response code="409">The room still holds stock, or the rule engine is running.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Admin)]
    [ProducesResponseType(typeof(RoomStatusChangeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomStatusChangeResponse>> Deactivate(int id, CancellationToken cancellationToken) =>
        Respond(await _rooms.DeactivateAsync(id, CurrentActor, cancellationToken));

    /// <summary>The room's requirement history, newest first, each marked Past, Current or Upcoming.</summary>
    /// <response code="200">The history.</response>
    /// <response code="403">A Room operator who is not assigned to this room.</response>
    /// <response code="404">No room has this id.</response>
    [HttpGet("{id:int}/requirements")]
    [ProducesResponseType(typeof(IReadOnlyList<RequirementResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RequirementResponse>>> GetRequirements(int id,
        CancellationToken cancellationToken) =>
        Respond(await _rooms.GetRequirementsAsync(id, CurrentActor, cancellationToken));

    /// <summary>
    /// Adds a NEW requirement row that applies from <c>effectiveFromUtc</c> (default: now). Older rows are
    /// never changed, so the history stays complete. Administrator only.
    /// </summary>
    /// <response code="201">The new requirement.</response>
    /// <response code="400">Validation failed (e.g. min ≥ max, start in the past).</response>
    /// <response code="404">No room has this id.</response>
    /// <response code="409">A requirement with the same start time already exists.</response>
    [HttpPost("{id:int}/requirements")]
    [Authorize(Roles = Admin)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(RequirementResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RequirementResponse>> AddRequirement(int id, CreateRequirementRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _rooms.AddRequirementAsync(id, request, CurrentActor, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetRequirements), new { id }, result.Value)
            : ToProblem(result);
    }

    /// <summary>
    /// The room's effective range (requirement made stricter by the products in stock), conflicts, outside
    /// limits with their formulas, and the risk over the next 48 h of forecast. Add <c>?withProductId=3</c>
    /// to preview the result as if that product were also in the room (nothing is saved).
    /// </summary>
    /// <response code="200">The conditions.</response>
    /// <response code="403">A Room operator who is not assigned to this room.</response>
    /// <response code="404">No room (or preview product) has this id.</response>
    [HttpGet("{id:int}/conditions")]
    [ProducesResponseType(typeof(RoomConditionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomConditionsResponse>> GetConditions(int id, [FromQuery] int? withProductId,
        CancellationToken cancellationToken) =>
        Respond(await _rooms.GetConditionsAsync(id, withProductId, CurrentActor, cancellationToken));

    /// <summary>Current stock per product, summed from the movements. Add <c>?asOfUtc=</c> for a past moment.</summary>
    /// <response code="200">The stock lines with quantity above zero.</response>
    /// <response code="400">asOfUtc is in the future.</response>
    /// <response code="403">A Room operator who is not assigned to this room.</response>
    /// <response code="404">No room has this id.</response>
    [HttpGet("{id:int}/stock")]
    [ProducesResponseType(typeof(RoomStockResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomStockResponse>> GetStock(int id, [FromQuery] DateTime? asOfUtc,
        CancellationToken cancellationToken) =>
        Respond(await _stock.GetStockAsync(id, asOfUtc, CurrentActor, cancellationToken));

    /// <summary>The room's stock movements, newest first, paged and filtered.</summary>
    /// <response code="200">One page of movements.</response>
    /// <response code="400">A filter value is invalid.</response>
    /// <response code="403">A Room operator who is not assigned to this room.</response>
    /// <response code="404">No room has this id.</response>
    [HttpGet("{id:int}/stock-movements")]
    [ProducesResponseType(typeof(PagedResult<StockMovementResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<StockMovementResponse>>> GetMovements(int id,
        [FromQuery] StockMovementQuery query, CancellationToken cancellationToken) =>
        Respond(await _stock.GetMovementsAsync(id, query, CurrentActor, cancellationToken));

    /// <summary>
    /// Records a stock movement IN or OUT. Stock is never edited directly: it is the sum of these rows.
    /// An OUT larger than the quantity in the room is refused (422).
    /// </summary>
    /// <response code="201">The movement and the quantity after it.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="403">A Room operator who is not assigned to this room.</response>
    /// <response code="404">No room or product has this id.</response>
    /// <response code="422">Not enough stock for this OUT, or the room is not Active for an IN.</response>
    [HttpPost("{id:int}/stock-movements")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(RecordMovementResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RecordMovementResponse>> RecordMovement(int id, RecordMovementRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _stock.RecordAsync(id, request, CurrentActor, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetMovements), new { id }, result.Value)
            : ToProblem(result);
    }

    private ActionResult Respond<T>(ServiceResult<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result);
}
