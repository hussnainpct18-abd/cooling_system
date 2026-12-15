using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using Polly.Timeout;
using StorageAlerts.Application.Weather;

namespace StorageAlerts.Infrastructure.Weather.OpenMeteo;

/// <summary>
/// Real weather from https://open-meteo.com (free, no API key). A "typed HttpClient": the
/// HttpClient it receives already has the base URL and the Polly pipeline (retry, circuit
/// breaker, timeouts) attached - see <see cref="WeatherHttpClientRegistration"/>.
/// </summary>
public sealed class OpenMeteoWeatherProvider : IWeatherProvider
{
    private readonly HttpClient _httpClient;
    private readonly WeatherOptions _options;
    private readonly ILogger<OpenMeteoWeatherProvider> _logger;

    public OpenMeteoWeatherProvider(HttpClient httpClient, IOptions<WeatherOptions> options,
        ILogger<OpenMeteoWeatherProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ProviderWeatherResult> GetWeatherAsync(double latitude, double longitude, CancellationToken ct)
    {
        var url = BuildUrl(latitude, longitude, _options.ForecastDays);

        try
        {
            // Retries / timeouts / circuit breaker all happen INSIDE this one call.
            using var response = await _httpClient.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
            {
                // Retries are already used up (or it was a 4xx that must not be retried).
                throw new WeatherProviderException(
                    $"Open-Meteo returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                    (int)response.StatusCode);
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            return OpenMeteoParser.Parse(json, DateTime.UtcNow, _logger);
        }
        // Translate technical exceptions into the ONE exception type the Application layer knows.
        catch (BrokenCircuitException ex)
        {
            throw new WeatherProviderException(
                "Circuit breaker is open: Open-Meteo calls are paused after repeated failures.", null, ex);
        }
        catch (TimeoutRejectedException ex)
        {
            throw new WeatherProviderException("Open-Meteo did not answer in time.", null, ex);
        }
        catch (HttpRequestException ex)
        {
            throw new WeatherProviderException($"Could not reach Open-Meteo: {ex.Message}", (int?)ex.StatusCode, ex);
        }
        catch (JsonException ex)
        {
            throw new WeatherProviderException("Open-Meteo sent data in an unexpected format.", 200, ex);
        }
    }

    /// <summary>
    /// timezone=GMT + timeformat=unixtime: every time comes back as UTC unix seconds.
    /// InvariantCulture: always "24.8607", never "24,8607" (some PC cultures use a comma).
    /// </summary>
    public static string BuildUrl(double latitude, double longitude, int forecastDays) =>
        string.Create(CultureInfo.InvariantCulture,
            $"v1/forecast?latitude={latitude}&longitude={longitude}" +
            $"&current=temperature_2m,relative_humidity_2m" +
            $"&hourly=temperature_2m,relative_humidity_2m" +
            $"&forecast_days={forecastDays}&timezone=GMT&timeformat=unixtime");
}
