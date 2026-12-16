using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Application.Auth;

/// <summary>Storage of users. Implemented with Dapper in Infrastructure.</summary>
public interface IUserRepository
{
    /// <summary>The user with this login name (active or not), or null.</summary>
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct);

    /// <summary>Inserts a user and returns the new id.</summary>
    Task<int> CreateAsync(User user, CancellationToken ct);
}

/// <summary>
/// Turns a password into a salted hash and checks a password against a hash.
/// Defined here so AuthService and the demo seeder use the SAME hasher, without knowing how it works.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string hash, string password);
}

/// <summary>Creates the signed access token (JWT) for a user who has logged in.</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(User user);
}

/// <summary>A signed token and the moment it stops being valid (UTC).</summary>
public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);
