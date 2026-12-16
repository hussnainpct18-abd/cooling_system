using System.Text.RegularExpressions;

namespace StorageAlerts.Api.Middleware;

/// <summary>
/// Gives every request a correlation id, so one request can be followed through all log lines
/// and matched with the error a client reports.
/// - Reads the "X-Correlation-Id" header if the caller sent a safe one, otherwise creates a new id.
/// - Sends it back in the response header (also on errors).
/// - Puts it in the ILogger scope, so every log line written during the request carries it.
/// - Stores it in HttpContext.Items, where ProblemDetails reads it ("correlationId" in error bodies).
/// It runs FIRST in the pipeline, so even the exception handler's log lines have it.
/// </summary>
public sealed partial class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    private const string ItemKey = "CorrelationId";

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = IsSafe(context.Request.Headers[HeaderName].ToString())
            ? context.Request.Headers[HeaderName].ToString()
            : Guid.NewGuid().ToString("N");

        context.Items[ItemKey] = correlationId;

        // OnStarting: headers can only be set before the body starts, and this also covers error responses.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await _next(context);
        }
    }

    /// <summary>The id of the current request, or null outside a request that went through this middleware.</summary>
    public static string? Get(HttpContext context) => context.Items.TryGetValue(ItemKey, out var value) ? value as string : null;

    /// <summary>
    /// Only short ids of letters, digits and - _ . : are accepted. Anything else (too long, spaces,
    /// line breaks) is replaced, so a caller cannot inject fake log lines or huge headers.
    /// </summary>
    private static bool IsSafe(string value) => SafeId().IsMatch(value);

    [GeneratedRegex("^[A-Za-z0-9._:-]{1,64}$")]
    private static partial Regex SafeId();
}
