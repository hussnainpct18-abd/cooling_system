using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StorageAlerts.Api.Health;

/// <summary>
/// Writes GET /health as JSON so you can see WHICH check is not healthy, e.g.
/// { "status": "Degraded", "checks": [ { "name": "weather-freshness", "status": "Degraded", ... } ] }.
/// HTTP status: 200 for Healthy and Degraded, 503 for Unhealthy (ASP.NET Core defaults).
/// Exception details are never written, only each check's own description.
/// </summary>
public static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        var body = new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description,
                durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds)
            })
        };

        return context.Response.WriteAsJsonAsync(body);
    }
}
