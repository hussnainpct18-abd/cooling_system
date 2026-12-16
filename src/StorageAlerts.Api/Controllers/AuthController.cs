using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using StorageAlerts.Application.Auth;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Infrastructure.Auth;

namespace StorageAlerts.Api.Controllers;

/// <summary>Login and "who am I". The token from login is used as "Authorization: Bearer &lt;token&gt;".</summary>
[Route("api/auth")]
public class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>Logs in with username and password and returns a JWT.</summary>
    /// <remarks>
    /// Example body (development demo users, see README "Demo accounts"):
    ///
    ///     { "username": "operator1", "password": "..." }
    ///
    /// The token carries the claims <c>sub</c> (user id), <c>unique_name</c>, <c>name</c>, <c>role</c>
    /// (RoomOperator / RegionalManager / Administrator) and <c>exp</c>. There is no refresh token: log in
    /// again after <c>expiresAtUtc</c>.
    /// </remarks>
    /// <response code="200">Logged in: token, expiry and the user.</response>
    /// <response code="400">Username or password missing.</response>
    /// <response code="401">Wrong username or password, or the user is disabled (same message for all).</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await _authService.LoginAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>The user of the current token (read from its claims, no database call).</summary>
    /// <response code="200">The logged-in user.</response>
    /// <response code="401">No valid token.</response>
    [HttpGet("me")]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public ActionResult<CurrentUserResponse> Me() => Ok(new CurrentUserResponse(
        int.Parse(User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value),
        User.FindFirst(JwtRegisteredClaimNames.UniqueName)!.Value,
        User.FindFirst(JwtTokenIssuer.NameClaim)!.Value,
        Enum.Parse<UserRole>(User.FindFirst(JwtTokenIssuer.RoleClaim)!.Value)));
}
