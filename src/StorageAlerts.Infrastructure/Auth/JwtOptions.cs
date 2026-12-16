using System.ComponentModel.DataAnnotations;

namespace StorageAlerts.Infrastructure.Auth;

/// <summary>
/// The "Jwt" section. Used to SIGN tokens (JwtTokenIssuer) and to CHECK them (JwtBearer in the Api), so
/// both sides always agree. Validated at startup: a missing or short key stops the API with a clear message.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Who created the token ("iss" claim).</summary>
    [Required]
    public string Issuer { get; set; } = "StorageAlerts.Api";

    /// <summary>Who the token is for ("aud" claim).</summary>
    [Required]
    public string Audience { get; set; } = "StorageAlerts.Clients";

    /// <summary>
    /// Secret HMAC-SHA256 key, at least 32 characters. NEVER in appsettings.json: set it with
    /// dotnet user-secrets or the Jwt__SigningKey environment variable.
    /// </summary>
    [Required(ErrorMessage = "Jwt:SigningKey is missing. Set it with dotnet user-secrets (see README).")]
    [MinLength(32, ErrorMessage = "Jwt:SigningKey must be at least 32 characters.")]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>How long a token is valid. No refresh tokens: after this the user logs in again.</summary>
    [Range(5, 1440)]
    public int ExpiryMinutes { get; set; } = 60;
}
