using Microsoft.AspNetCore.Identity;
using StorageAlerts.Application.Auth;
using StorageAlerts.Domain.Entities;

namespace StorageAlerts.Infrastructure.Auth;

/// <summary>
/// Uses ASP.NET Core Identity's PasswordHasher: PBKDF2 (HMAC-SHA512, 100,000 iterations) with a random salt
/// per password, stored together in one string. Slow on purpose, so stolen hashes are hard to crack.
/// We reuse Microsoft's tested code instead of writing our own crypto.
/// </summary>
public sealed class AspNetPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string hash, string password) =>
        _hasher.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
}
