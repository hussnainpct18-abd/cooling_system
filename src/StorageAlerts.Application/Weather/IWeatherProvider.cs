namespace StorageAlerts.Application.Weather;

/// <summary>
/// Any source of weather data. The Application layer only knows THIS interface, never
/// Open-Meteo or its JSON. Swapping provider = a new class in Infrastructure + one config value.
/// </summary>
public interface IWeatherProvider
{
    /// <summary>Current observation + hourly forecast for one point.</summary>
    /// <exception cref="WeatherProviderException">The provider could not deliver data.</exception>
    Task<ProviderWeatherResult> GetWeatherAsync(double latitude, double longitude, CancellationToken ct);
}

/// <summary>Provider-neutral result: plain values, all times UTC.</summary>
/// <param name="ProviderName">Stored in weather_readings.source, e.g. "open-meteo".</param>
/// <param name="Observation">The current reading, or null if the provider sent no valid one.</param>
/// <param name="Forecasts">Hourly forecast readings (only current and future hours).</param>
public sealed record ProviderWeatherResult(
    string ProviderName,
    ProviderReading? Observation,
    IReadOnlyList<ProviderReading> Forecasts);

/// <summary>One temperature + humidity value at one UTC time.</summary>
public sealed record ProviderReading(DateTime ValidAtUtc, decimal TemperatureC, decimal HumidityPct);

/// <summary>
/// Thrown by any IWeatherProvider when it cannot deliver data (network down, HTTP error,
/// timeout, circuit open, bad JSON). Lets the Application layer handle ONE exception type
/// without knowing about HttpClient or Polly.
/// </summary>
public sealed class WeatherProviderException : Exception
{
    public WeatherProviderException(string message, int? httpStatus = null, Exception? innerException = null)
        : base(message, innerException)
    {
        HttpStatus = httpStatus;
    }

    /// <summary>HTTP status code if the provider answered with one, otherwise null.</summary>
    public int? HttpStatus { get; }
}
