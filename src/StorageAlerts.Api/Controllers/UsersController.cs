using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Users;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// User accounts. Administrator only. Passwords are only ever sent TO the server (create, reset); no
/// response contains a password or a hash.
/// </summary>
[Route("api/users")]
[Authorize(Roles = nameof(UserRole.Administrator))]
public class UsersController : ApiControllerBase
{
    private readonly IUserService _users;

    public UsersController(IUserService users)
    {
        _users = users;
    }

    /// <summary>All users with their assigned rooms, ordered by username.</summary>
    /// <response code="200">The users.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UserResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await _users.GetAllAsync(cancellationToken));

    /// <summary>Creates a user.</summary>
    /// <response code="201">Created (the response has no password).</response>
    /// <response code="400">Validation failed (e.g. weak password, unknown room).</response>
    /// <response code="409">The username is taken.</response>
    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var result = await _users.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result);
    }

    /// <summary>Changes display name, role, active flag and room assignments.</summary>
    /// <response code="200">The updated user.</response>
    /// <response code="400">Validation failed.</response>
    /// <response code="404">No user has this id.</response>
    /// <response code="422">An administrator tried to deactivate or demote themselves.</response>
    [HttpPut("{id:int}")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UserResponse>> Update(int id, UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _users.UpdateAsync(id, request, CurrentActor, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Sets a new password for a user.</summary>
    /// <response code="204">Done.</response>
    /// <response code="400">The password is too weak.</response>
    /// <response code="404">No user has this id.</response>
    [HttpPost("{id:int}/reset-password")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(int id, ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _users.ResetPasswordAsync(id, request, cancellationToken);
        return result.IsSuccess ? NoContent() : ToProblem(result);
    }
}
