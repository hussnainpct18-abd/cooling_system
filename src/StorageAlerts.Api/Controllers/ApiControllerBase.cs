using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using StorageAlerts.Api.ErrorHandling;
using StorageAlerts.Application.Common;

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

            case ResultStatus.Conflict:
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflict", detail: result.Error);

            default:
                throw new InvalidOperationException($"ToProblem called with status {result.Status}.");
        }
    }
}
