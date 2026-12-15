using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Weather;

namespace StorageAlerts.Infrastructure.Weather;

/// <summary>
/// Part of GET /health. "Degraded" if ANY active location has had no successful weather fetch
/// within StaleAfterMinutes. Stale weather means we cannot judge the rooms: that is a warning
/// sign for operators, even though the API itself still works.
/// </summary>
public sealed class WeatherFreshnessHealthCheck : IHealthCheck
{
    private readonly IWeatherFetchRunRepository _runs;
    private readonly WeatherOptions _options;

    public WeatherFreshnessHealthCheck(IWeatherFetchRunRepository runs, IOptions<WeatherOptions> options)
    {
        _runs = runs;
        _options = options.Value;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoffUtc = DateTime.UtcNow.AddMinutes(-_options.StaleAfterMinutes);
        var staleLocations = await _runs.GetStaleLocationNamesAsync(cutoffUtc, cancellationToken);

        return staleLocations.Count == 0
            ? HealthCheckResult.Healthy($"All active locations have weather from the last {_options.StaleAfterMinutes} minutes.")
            : HealthCheckResult.Degraded(
                $"No successful weather fetch in the last {_options.StaleAfterMinutes} minutes for: " +
                string.Join(", ", staleLocations));
    }
}
