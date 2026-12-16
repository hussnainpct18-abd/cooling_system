using FluentValidation;
using Microsoft.Extensions.Logging;
using StorageAlerts.Application.Common;

namespace StorageAlerts.Application.Auth;

/// <summary>The login use case.</summary>
public interface IAuthService
{
    Task<ServiceResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct);
}

/// <summary>
/// Checks username + password and issues a JWT. Knows nothing about HTTP or how the token is signed:
/// it only uses the repository, the hasher and the token issuer interfaces.
/// </summary>
public sealed class AuthService : IAuthService
{
    /// <summary>The same message for "unknown user", "wrong password" and "disabled": no hints for attackers.</summary>
    public const string InvalidCredentialsMessage = "Invalid username or password.";

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly IAccessTokenIssuer _tokenIssuer;
    private readonly IValidator<LoginRequest> _validator;
    private readonly ILogger<AuthService> _logger;

    public AuthService(IUserRepository users, IPasswordHasher hasher, IAccessTokenIssuer tokenIssuer,
        IValidator<LoginRequest> validator, ILogger<AuthService> logger)
    {
        _users = users;
        _hasher = hasher;
        _tokenIssuer = tokenIssuer;
        _validator = validator;
        _logger = logger;
    }

    public async Task<ServiceResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<LoginResponse>.Invalid(validation.ToErrorDictionary());
        }

        var user = await _users.GetByUsernameAsync(request.Username.Trim(), ct);
        if (user is null || !user.IsActive || !_hasher.Verify(user.PasswordHash, request.Password))
        {
            // Logged WITHOUT the password, so failed logins can be noticed but secrets never reach the log.
            _logger.LogWarning("Failed login for username {Username}.", request.Username.Trim());
            return ServiceResult<LoginResponse>.Unauthorized(InvalidCredentialsMessage);
        }

        var token = _tokenIssuer.Issue(user);
        _logger.LogInformation("User {UserId} ({Role}) logged in.", user.Id, user.Role);

        return ServiceResult<LoginResponse>.Success(new LoginResponse(token.Token, "Bearer", token.ExpiresAtUtc,
            new CurrentUserResponse(user.Id, user.Username, user.DisplayName, user.Role)));
    }
}
