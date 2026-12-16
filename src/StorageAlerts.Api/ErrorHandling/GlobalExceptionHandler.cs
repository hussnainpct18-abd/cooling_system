using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Common;
using StorageAlerts.Infrastructure.Persistence;

namespace StorageAlerts.Api.ErrorHandling;

/// <summary>
/// Last line of defence: turns any exception nobody else handled into ONE clean ProblemDetails response.
///
///   FluentValidation.ValidationException   -> 400 with the field names ("errors")
///   NotFoundException                      -> 404
///   ConflictException (incl. duplicates)   -> 409
///   BusinessRuleException                  -> 422
///   database unavailable / timeout         -> 503 + "Retry-After" header
///   client closed the request              -> nothing sent (the client is gone), logged only
///   anything else                          -> 500 with a generic message
///
/// Each error is logged exactly once, here, inside the correlation-id scope. The full exception
/// (stack trace) is added to the body ONLY in Development, so internals never leak in production.
/// Normal business outcomes do NOT come here: services return a ServiceResult instead.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    /// <summary>Seconds a client should wait before retrying when the database is down.</summary>
    public const int RetryAfterSeconds = 30;

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(IProblemDetailsService problemDetailsService, IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _environment = environment;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception,
        CancellationToken cancellationToken)
    {
        // The caller closed the connection (browser tab closed, timeout on their side). Nobody is
        // listening, so we write no body; it is not a server error either.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request {Method} {Path} was cancelled by the client.",
                httpContext.Request.Method, httpContext.Request.Path.Value);
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var problem = CreateProblem(exception);
        var status = problem.Status!.Value;

        if (status >= 500)
        {
            // Our fault or the database's: full exception in the log.
            _logger.LogError(exception, "Request {Method} {Path} failed with {StatusCode}.",
                httpContext.Request.Method, httpContext.Request.Path.Value, status);
        }
        else
        {
            // The caller's mistake: a short warning is enough, no stack trace.
            _logger.LogWarning("Request {Method} {Path} rejected with {StatusCode}: {ExceptionType}: {Message}",
                httpContext.Request.Method, httpContext.Request.Path.Value, status, exception.GetType().Name,
                exception.Message);
        }

        if (status == StatusCodes.Status503ServiceUnavailable)
        {
            httpContext.Response.Headers.RetryAfter = RetryAfterSeconds.ToString();
        }

        if (_environment.IsDevelopment())
        {
            problem.Extensions["exception"] = exception.ToString(); // stack trace for developers only
        }

        httpContext.Response.StatusCode = status;
        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem
        });
    }

    /// <summary>Exception -> status code + safe message. Only OUR exception types show their message.</summary>
    private static ProblemDetails CreateProblem(Exception exception) => exception switch
    {
        ValidationException validation => new ValidationProblemDetails(
            validation.Errors
                .GroupBy(e => ProblemDetailsSetup.ToJsonFieldName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred."
        },

        NotFoundException => Problem(StatusCodes.Status404NotFound, "Not found", exception.Message),
        ConflictException => Problem(StatusCodes.Status409Conflict, "Conflict", exception.Message),
        BusinessRuleException => Problem(StatusCodes.Status422UnprocessableEntity, "Business rule violated",
            exception.Message),

        _ when DatabaseErrors.IsUnavailable(exception) => Problem(StatusCodes.Status503ServiceUnavailable,
            "Service temporarily unavailable",
            $"The database is not reachable right now. Please try again in {RetryAfterSeconds} seconds."),

        // Unknown exception: its message may contain SQL, file paths, ... so it is NOT sent to the client.
        _ => Problem(StatusCodes.Status500InternalServerError, "An unexpected error occurred.",
            "Please try again later. Quote the correlationId if you contact support.")
    };

    private static ProblemDetails Problem(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };
}
