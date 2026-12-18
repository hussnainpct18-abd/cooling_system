using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Locations;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// Locations (cities/sites) where cold storage rooms are. The controller is deliberately
/// thin: it receives HTTP, calls <see cref="ILocationService"/>, and returns HTTP.
/// It never touches the repository or SQL.
/// Reading needs any logged-in user; creating, changing and deleting need the Administrator role.
/// </summary>
[Route("api/locations")]
public class LocationsController : ApiControllerBase
{
    private readonly ILocationService _locationService;

    public LocationsController(ILocationService locationService)
    {
        _locationService = locationService;
    }

    /// <summary>Lists all active locations. An Administrator may add <c>?includeInactive=true</c>.</summary>
    /// <param name="includeInactive">Also list deactivated locations (Administrator only).</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">The list (may be empty).</response>
    /// <response code="403">includeInactive asked by someone who is not an Administrator.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<LocationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<LocationResponse>>> GetAll([FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        if (!includeInactive)
        {
            return Ok(await _locationService.GetAllAsync(cancellationToken));
        }

        return CurrentActor.IsAdministrator
            ? Ok(await _locationService.GetAllIncludingInactiveAsync(cancellationToken))
            : ToProblem(ServiceResult.Forbidden("Only an Administrator can see deactivated locations."));
    }

    /// <summary>Gets one active location by id.</summary>
    /// <param name="id">Location id.</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">The location.</response>
    /// <response code="404">No active location has this id.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(LocationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LocationResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await _locationService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Creates a location.</summary>
    /// <remarks>
    /// Example body:
    ///
    ///     {
    ///       "name": "Multan",
    ///       "countryCode": "PK",
    ///       "latitude": 30.1575,
    ///       "longitude": 71.5249,
    ///       "timeZone": "Asia/Karachi"
    ///     }
    /// </remarks>
    /// <response code="201">Created. The Location header holds the new resource URL.</response>
    /// <response code="400">Validation failed. "errors" lists each field and its messages.</response>
    /// <response code="409">A location with the same name and country already exists.</response>
    /// <response code="403">Only an Administrator may create locations.</response>
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Administrator))]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(LocationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LocationResponse>> Create(CreateLocationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _locationService.CreateAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            return ToProblem(result);
        }

        // 201 + "Location: /api/locations/{id}" header + the created object in the body.
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Updates a location. Send <c>isActive</c> to deactivate or reactivate it.</summary>
    /// <response code="200">The updated location.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="404">No location has this id.</response>
    /// <response code="409">Another location already has this name and country, or it still has active rooms.</response>
    [HttpPut("{id:int}")]
    [Authorize(Roles = nameof(UserRole.Administrator))]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(LocationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LocationResponse>> Update(int id, UpdateLocationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _locationService.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Deactivates a location (soft delete: the row stays for history/audit).</summary>
    /// <response code="204">Deactivated.</response>
    /// <response code="404">No active location has this id.</response>
    /// <response code="409">The location still has active rooms.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = nameof(UserRole.Administrator))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await _locationService.DeleteAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : ToProblem(result);
    }
}
