using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using StorageAlerts.Api.Middleware;

namespace StorageAlerts.Api.ErrorHandling;

/// <summary>
/// One place that decides what EVERY error body contains, so all errors have the same shape:
/// controller results (400/404/409), model-binding errors, the exception handler (422/500/503),
/// and empty status codes such as 401/403/404 turned into ProblemDetails by UseStatusCodePages.
/// </summary>
public static class ProblemDetailsSetup
{
    /// <summary>Adds "traceId" and "correlationId" to a ProblemDetails body.</summary>
    public static void Customize(ProblemDetailsContext context)
    {
        var httpContext = context.HttpContext;

        context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        var correlationId = CorrelationIdMiddleware.Get(httpContext);
        if (correlationId is not null)
        {
            context.ProblemDetails.Extensions["correlationId"] = correlationId;
        }
    }

    /// <summary>
    /// Used for model-binding errors (bad JSON, "abc" for a number, unknown enum value). Same 400 shape as
    /// the FluentValidation errors, with field names in camelCase like the JSON ("type", not "Type").
    /// </summary>
    public static IActionResult InvalidModelState(ActionContext context)
    {
        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(context.HttpContext, context.ModelState);

        var camelCased = problem.Errors.ToDictionary(e => ToJsonFieldName(e.Key), e => e.Value);
        problem.Errors.Clear();
        foreach (var (field, messages) in camelCased)
        {
            problem.Errors[field] = messages;
        }

        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }

    /// <summary>"CountryCode" -> "countryCode". JSON paths such as "$.latitude" are kept as they are.</summary>
    public static string ToJsonFieldName(string field) =>
        field.StartsWith('$') ? field : JsonNamingPolicy.CamelCase.ConvertName(field);
}
