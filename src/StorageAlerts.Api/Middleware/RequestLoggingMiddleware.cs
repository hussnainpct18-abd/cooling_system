using System.Diagnostics;
using System.Security.Claims;

namespace StorageAlerts.Api.Middleware;

/// <summary>
/// Writes ONE log line per request: method, path, status code, duration, correlation id and the
/// user id (when someone is logged in). It deliberately logs the PATH only: never the query string,
/// headers or body, because those can hold passwords or tokens.
/// It sits outside the exception handler, so it also sees the final status of failed requests (500, 503 ...).
/// </summary>
public sealed class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();
            var statusCode = context.Response.StatusCode;

            // NameIdentifier ("sub" claim) is filled once JWT authentication is added; until then "anonymous".
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";

            // Always Information: this is a summary line. The ERROR itself (with its details) is logged once,
            // by GlobalExceptionHandler, so a failure never shows up as two error entries.
            _logger.LogInformation(
                "HTTP {Method} {Path} responded {StatusCode} in {DurationMs} ms (correlationId {CorrelationId}, user {UserId})",
                context.Request.Method, context.Request.Path.Value, statusCode, stopwatch.ElapsedMilliseconds,
                CorrelationIdMiddleware.Get(context), userId);
        }
    }
}
