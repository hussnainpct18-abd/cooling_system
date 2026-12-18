using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.IdentityModel.JsonWebTokens;
using StorageAlerts.Api.ErrorHandling;
using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Enums;
using StorageAlerts.Infrastructure.Auth;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// Shared base for all controllers. Its one job: turn a failed <see cref="ServiceResult"/>
/// into the right HTTP ProblemDetails response (RFC 7807). Every future controller
/// (rooms, alerts, ...) reuses this, so error responses look the same everywhere.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>The logged-in user's id, from the token's "sub" claim (the fallback policy guarantees a token).</summary>
    protected int CurrentUserId => int.Parse(User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);

    /// <summary>
    /// The logged-in user (id + role from the token). Services use it for checks that depend on WHO asks,
    /// e.g. an operator may only see the rooms assigned to them.
    /// </summary>
    protected Actor CurrentActor => new(CurrentUserId,
        Enum.Parse<UserRole>(User.FindFirst(JwtTokenIssuer.RoleClaim)!.Value));

    protected ActionResult ToProblem(ServiceResult result)
    {
        switch (result.Status)
        {
            case ResultStatus.ValidationFailed:
                var modelState = new ModelStateDictionary();
                foreach (var (field, messages) in result.ValidationErrors)
                {
                    // "CountryCode" -> "countryCode", to match the JSON property names.
                    var jsonName = ProblemDetailsSetup.ToJsonFieldName(field);
                    foreach (var message in messages)
                    {
                        modelState.AddModelError(jsonName, message);
                    }
                }
                return ValidationProblem(modelState); // 400

            case ResultStatus.NotFound:
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found", detail: result.Error);

            case ResultStatus.Unauthorized:
                return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized", detail: result.Error);

            case ResultStatus.Forbidden:
                return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Forbidden", detail: result.Error);

            case ResultStatus.Conflict:
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflict", detail: result.Error);

            case ResultStatus.BusinessRuleViolated:
                // 422: the request is well-formed, but a business rule refuses it (e.g. stock would go below zero).
                return Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Not allowed",
                    detail: result.Error);

            default:
                throw new InvalidOperationException($"ToProblem called with status {result.Status}.");
        }
    }
}
