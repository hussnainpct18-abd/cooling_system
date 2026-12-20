using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using StorageAlerts.Application.Auth;
using StorageAlerts.Infrastructure;
using StorageAlerts.Infrastructure.Auth;

namespace StorageAlerts.Api.Auth;

/// <summary>
/// JWT authentication, role-based authorization and CORS for the API.
/// - Every endpoint needs a valid token (fallback policy) unless it says [AllowAnonymous]
///   (login, /health). Roles are checked with [Authorize(Roles = ...)] on the controllers.
/// - 401 and 403 are written as ProblemDetails, like every other error.
/// - CORS lets the browser frontend (other origin) call the API; origins come from Cors:AllowedOrigins.
/// </summary>
public static class AuthSetup
{
    public const string FrontendCorsPolicy = "Frontend";

    public static IServiceCollection AddApiAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddJwtTokenIssuer(configuration);
        // The login use case lives here (not in AddApplication) because it needs the token issuer above,
        // which only the API has. The password hasher comes from AddInfrastructure.
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();

        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep the short claim names ("role", "sub") instead of long .NET URIs, so the API and the
                // frontend read the same names.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = JwtTokenIssuer.CreateKey(jwt.SigningKey),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30), // small tolerance for clock differences
                    NameClaimType = JwtTokenIssuer.NameClaim,
                    RoleClaimType = JwtTokenIssuer.RoleClaim
                };
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = WriteUnauthorizedAsync,
                    OnForbidden = WriteForbiddenAsync
                };
            });

        // Fallback policy = "logged in" for every endpoint that has no [Authorize]/[AllowAnonymous] of its own.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Correlation-Id", "Retry-After", "Location")));

        return services;
    }

    /// <summary>401: no token, a bad token, or an expired one. Tells the client which, without secrets.</summary>
    private static async Task WriteUnauthorizedAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse(); // we write the response ourselves (instead of an empty 401)

        var detail = context.AuthenticateFailure is SecurityTokenExpiredException
            ? "Your session has expired. Please log in again."
            : "You must log in to use this endpoint (send 'Authorization: Bearer <token>').";

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
        await WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "Unauthorized", detail);
    }

    /// <summary>403: logged in, but the role is not allowed to do this.</summary>
    private static Task WriteForbiddenAsync(ForbiddenContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden, "Forbidden",
            "Your role does not allow this action.");
    }

    private static async Task WriteProblemAsync(HttpContext httpContext, int status, string title, string detail)
    {
        var problemDetails = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail }
        });
    }
}
