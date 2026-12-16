using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Auth;

/// <summary>Body of POST /api/auth/login.</summary>
public sealed record LoginRequest
{
    /// <summary>Login name, e.g. "operator1".</summary>
    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

/// <summary>Who is logged in. Returned by login and by GET /api/auth/me.</summary>
public sealed record CurrentUserResponse(int Id, string Username, string DisplayName, UserRole Role);

/// <summary>
/// Successful login. Send <c>accessToken</c> as "Authorization: Bearer &lt;token&gt;" on every request
/// until <c>expiresAtUtc</c>; after that, log in again (there is no refresh token).
/// </summary>
public sealed record LoginResponse(string AccessToken, string TokenType, DateTime ExpiresAtUtc,
    CurrentUserResponse User);
