using Microsoft.Extensions.Options;
using StorageAlerts.Application.Weather;

namespace StorageAlerts.Infrastructure.Weather;

/// <summary>
/// Generates believable weather with NO internet (Weather:Provider = "Fake").
/// Used for offline demos and tests, and it proves the provider can be swapped
/// without touching any Application code.
/// </summary>
public sealed class FakeWeatherProvider : IWeatherProvider
{
    public const string ProviderName = "fake";

    private readonly WeatherOptions _options;

    public FakeWeatherProvider(IOptions<WeatherOptions> options)
    {
        _options = options.Value;
    }

    public Task<ProviderWeatherResult> GetWeatherAsync(double latitude, double longitude, CancellationToken ct)
    {
        var nowUtc = DateTime.UtcNow;
        var startOfHour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);

        // Warmer near the equator; a daily cycle that peaks in the afternoon (roughly 10:00 UTC
        // for Pakistan = 15:00 local); a little random noise.
        var baseTemperature = 32.0 - Math.Abs(latitude) * 0.5;

        var observation = Create(new DateTime(nowUtc.Ticks - nowUtc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc));
        var forecasts = Enumerable.Range(0, _options.ForecastDays * 24)
            .Select(hour => Create(startOfHour.AddHours(hour)))
            .ToList();

        return Task.FromResult(new ProviderWeatherResult(ProviderName, observation, forecasts));

        ProviderReading Create(DateTime validAtUtc)
        {
            var dailyWave = Math.Sin(2 * Math.PI * (validAtUtc.Hour - 4) / 24.0); // +1 around 10:00 UTC
            var temperature = baseTemperature + 6 * dailyWave + (Random.Shared.NextDouble() - 0.5) * 2;
            var humidity = Math.Clamp(55 - 20 * dailyWave + (Random.Shared.NextDouble() - 0.5) * 10, 5, 100);
            return new ProviderReading(validAtUtc, Math.Round((decimal)temperature, 2), Math.Round((decimal)humidity, 2));
        }
    }
}
