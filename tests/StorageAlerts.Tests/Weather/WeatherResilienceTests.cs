using System.Net;
using Microsoft.Extensions.DependencyInjection;
using StorageAlerts.Application.Weather;
using StorageAlerts.Infrastructure.Weather;
using StorageAlerts.Infrastructure.Weather.OpenMeteo;

namespace StorageAlerts.Tests.Weather;

/// <summary>
/// Tests the REAL Polly pipeline from WeatherHttpClientRegistration. Only the network is fake:
/// a handler that replays prepared HTTP responses and counts the calls.
/// </summary>
public class WeatherResilienceTests
{
    private const string ValidJson = """
        {"current":{"time":1797244200,"temperature_2m":23.3,"relative_humidity_2m":62},
         "hourly":{"time":[],"temperature_2m":[],"relative_humidity_2m":[]}}
        """;

    /// <summary>Fake network: returns the given status codes in order, then keeps repeating the last.</summary>
    private sealed class ScriptedHandler(params HttpStatusCode[] statusCodes) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var status = statusCodes[Math.Min(Calls, statusCodes.Length - 1)];
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(status == HttpStatusCode.OK ? ValidJson : "error")
            });
        }
    }

    /// <summary>Builds the provider exactly like the app does, but with the fake network and 0 s retry delay.</summary>
    private static OpenMeteoWeatherProvider CreateProvider(ScriptedHandler handler)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOptions<WeatherOptions>().Configure(o =>
        {
            o.BaseUrl = "https://open-meteo.test/";
            o.RetryCount = 3;
            o.RetryBaseDelaySeconds = 0; // keep the test fast
        });
        services.AddOpenMeteoHttpClient().ConfigurePrimaryHttpMessageHandler(() => handler);

        return services.BuildServiceProvider().GetRequiredService<OpenMeteoWeatherProvider>();
    }

    [Fact]
    public async Task TemporaryServerErrors_AreRetried_ThenSucceed()
    {
        var handler = new ScriptedHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable,
            HttpStatusCode.OK);
        var provider = CreateProvider(handler);

        var result = await provider.GetWeatherAsync(24.86, 67.0, CancellationToken.None);

        Assert.NotNull(result.Observation);
        Assert.Equal(3, handler.Calls); // 503, 503 (retried), 200
    }

    [Fact]
    public async Task BadRequest_IsNotRetried()
    {
        var handler = new ScriptedHandler(HttpStatusCode.BadRequest);
        var provider = CreateProvider(handler);

        var ex = await Assert.ThrowsAsync<WeatherProviderException>(
            () => provider.GetWeatherAsync(24.86, 67.0, CancellationToken.None));

        Assert.Equal(400, ex.HttpStatus);
        Assert.Equal(1, handler.Calls); // a 4xx will not fix itself: exactly one call
    }
}
