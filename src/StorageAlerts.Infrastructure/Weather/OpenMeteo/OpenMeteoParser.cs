using System.Text.Json;
using Microsoft.Extensions.Logging;
using StorageAlerts.Application.Weather;

namespace StorageAlerts.Infrastructure.Weather.OpenMeteo;

/// <summary>
/// Turns Open-Meteo JSON into provider-neutral readings. A pure function (no HTTP, no clock),
/// so the unit tests can feed it a saved JSON file and a fixed "now".
/// </summary>
public static class OpenMeteoParser
{
    public const string ProviderName = "open-meteo";

    // Values outside these ranges are physically impossible at ground level: data error.
    private const decimal MinTemperatureC = -90m;
    private const decimal MaxTemperatureC = 60m;
    private const decimal MinHumidityPct = 0m;
    private const decimal MaxHumidityPct = 100m;

    /// <param name="json">The response body.</param>
    /// <param name="utcNow">"Now", used to drop forecast hours that are already in the past.</param>
    /// <param name="logger">Used to warn about rejected values.</param>
    /// <exception cref="JsonException">The body is not valid JSON.</exception>
    /// <exception cref="WeatherProviderException">The JSON is valid but has an unexpected shape.</exception>
    public static ProviderWeatherResult Parse(string json, DateTime utcNow, ILogger logger)
    {
        var response = JsonSerializer.Deserialize<OpenMeteoResponse>(json)
                       ?? throw new WeatherProviderException("Open-Meteo returned an empty response.");

        // "current" -> one Observation.
        ProviderReading? observation = null;
        if (response.Current is { } current)
        {
            observation = TryCreateReading(current.Time, current.Temperature, current.Humidity, "current", logger);
        }

        // "hourly" -> Forecasts, but only from the start of the current UTC hour onwards.
        var forecasts = new List<ProviderReading>();
        if (response.Hourly is { } hourly)
        {
            if (hourly.Time.Length != hourly.Temperature.Length || hourly.Time.Length != hourly.Humidity.Length)
            {
                throw new WeatherProviderException("Open-Meteo hourly arrays have different lengths.");
            }

            var startOfCurrentHour = new DateTime(utcNow.Year, utcNow.Month, utcNow.Day, utcNow.Hour, 0, 0,
                DateTimeKind.Utc);

            for (var i = 0; i < hourly.Time.Length; i++)
            {
                if (ToUtc(hourly.Time[i]) < startOfCurrentHour)
                {
                    continue; // a forecast for an hour that has passed is neither useful nor an observation
                }

                var reading = TryCreateReading(hourly.Time[i], hourly.Temperature[i], hourly.Humidity[i], "hourly", logger);
                if (reading is not null)
                {
                    forecasts.Add(reading);
                }
            }
        }

        return new ProviderWeatherResult(ProviderName, observation, forecasts);
    }

    /// <summary>Unix seconds -> UTC DateTime. We never parse provider local times.</summary>
    public static DateTime ToUtc(long unixSeconds) => DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime;

    /// <summary>Returns null (skip) for missing or impossible values.</summary>
    private static ProviderReading? TryCreateReading(long unixTime, decimal? temperature, decimal? humidity,
        string section, ILogger logger)
    {
        if (temperature is null || humidity is null)
        {
            return null; // the provider has no value for this hour: skip quietly
        }

        var validAtUtc = ToUtc(unixTime);

        if (temperature < MinTemperatureC || temperature > MaxTemperatureC ||
            humidity < MinHumidityPct || humidity > MaxHumidityPct)
        {
            logger.LogWarning(
                "Open-Meteo {Section} value rejected at {ValidAtUtc:O}: temperature {Temperature} C, humidity {Humidity} %.",
                section, validAtUtc, temperature, humidity);
            return null;
        }

        return new ProviderReading(validAtUtc, temperature.Value, humidity.Value);
    }
}
