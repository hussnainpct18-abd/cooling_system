using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Timeout;
using StorageAlerts.Application.Weather;
using StorageAlerts.Infrastructure.Weather.OpenMeteo;

namespace StorageAlerts.Infrastructure.Weather;

/// <summary>
/// Registers the Open-Meteo typed HttpClient with an explicit Polly v8 resilience pipeline
/// (package Microsoft.Extensions.Http.Resilience). Public so the tests can build the SAME pipeline.
/// </summary>
public static class WeatherHttpClientRegistration
{
    public const string PipelineName = "open-meteo";

    public static IHttpClientBuilder AddOpenMeteoHttpClient(this IServiceCollection services)
    {
        var httpClientBuilder = services.AddHttpClient<OpenMeteoWeatherProvider>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<WeatherOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
            client.Timeout = Timeout.InfiniteTimeSpan; // Polly owns ALL timeouts (see below)
        });

        httpClientBuilder.AddResilienceHandler(PipelineName, (pipeline, context) =>
        {
            var options = context.ServiceProvider.GetRequiredService<IOptions<WeatherOptions>>().Value;
            var logger = context.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("StorageAlerts.Weather.Resilience");

            // WHY THIS ORDER? Each strategy wraps the ones added after it (outer -> inner):
            //   1. Total timeout   (outermost): hard upper limit for the WHOLE call, retries and
            //      waiting included, so one city can never hold a run for minutes.
            //   2. Retry: if an attempt fails with a temporary error, wait and try again.
            //   3. Circuit breaker: sits INSIDE retry, so it sees every single attempt. If half of
            //      recent attempts fail, it "opens" and following calls fail instantly instead of
            //      hammering a provider that is down. (Retry does not retry a "circuit open" error.)
            //   4. Attempt timeout (innermost): limits ONE HTTP attempt. A hanging attempt is cut
            //      off, counted as a failure by the breaker, and retried by the retry strategy.

            // 1. Total request timeout
            pipeline.AddTimeout(TimeSpan.FromSeconds(options.TotalTimeoutSeconds));

            // 2. Retry: exponential backoff (2 s, 4 s, 8 s ...) + jitter (random spread, so many
            //    clients do not retry at the same instant). Honors "Retry-After" on 429.
            if (options.RetryCount > 0)
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = options.RetryCount,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = TimeSpan.FromSeconds(options.RetryBaseDelaySeconds),
                    ShouldRetryAfterHeader = true,
                    ShouldHandle = args => ValueTask.FromResult(IsTransientFailure(args.Outcome)),
                    OnRetry = args =>
                    {
                        logger.LogWarning(
                            "Open-Meteo attempt failed ({Reason}). Retry {Retry} of {MaxRetries} in {DelayMs:0} ms.",
                            Describe(args.Outcome), args.AttemptNumber + 1, options.RetryCount,
                            args.RetryDelay.TotalMilliseconds);
                        return ValueTask.CompletedTask;
                    }
                });
            }

            // 3. Circuit breaker
            pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,                          // open when 50% of attempts fail...
                MinimumThroughput = 5,                       // ...out of at least 5 attempts...
                SamplingDuration = TimeSpan.FromSeconds(60), // ...within the last 60 s
                BreakDuration = TimeSpan.FromSeconds(120),   // then fail fast for 120 s
                ShouldHandle = args => ValueTask.FromResult(IsTransientFailure(args.Outcome)),
                OnOpened = args =>
                {
                    logger.LogError("Open-Meteo circuit OPENED for {Seconds} s after repeated failures ({Reason}).",
                        args.BreakDuration.TotalSeconds, Describe(args.Outcome));
                    return ValueTask.CompletedTask;
                },
                OnHalfOpened = _ =>
                {
                    logger.LogInformation("Open-Meteo circuit HALF-OPEN: sending one trial request.");
                    return ValueTask.CompletedTask;
                },
                OnClosed = _ =>
                {
                    logger.LogInformation("Open-Meteo circuit CLOSED: calls are flowing normally again.");
                    return ValueTask.CompletedTask;
                }
            });

            // 4. Per-attempt timeout
            pipeline.AddTimeout(TimeSpan.FromSeconds(options.AttemptTimeoutSeconds));
        });

        return httpClientBuilder;
    }

    /// <summary>
    /// Temporary problems that may fix themselves: network error, timeout, 5xx, 408, 429.
    /// Any other 4xx (e.g. 400 bad request) is OUR mistake: retrying would only repeat it.
    /// </summary>
    public static bool IsTransientFailure(Outcome<HttpResponseMessage> outcome) => outcome switch
    {
        { Exception: HttpRequestException } => true,
        { Exception: TimeoutRejectedException } => true,
        { Result: { } response } => (int)response.StatusCode >= 500
                                    || response.StatusCode is HttpStatusCode.RequestTimeout
                                        or HttpStatusCode.TooManyRequests,
        _ => false
    };

    private static string Describe(Outcome<HttpResponseMessage> outcome) =>
        outcome.Exception is { } ex
            ? ex.GetType().Name
            : $"HTTP {(int?)outcome.Result?.StatusCode}";
}
