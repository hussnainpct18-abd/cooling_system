using System.ComponentModel.DataAnnotations;

namespace StorageAlerts.Application.Weather;

/// <summary>
/// The "Weather" section of appsettings.json, as a typed class.
/// The [Range]/[Required] attributes are checked at STARTUP (ValidateOnStart), so a bad value
/// stops the app immediately with a clear message instead of failing at 3 am.
/// </summary>
public sealed class WeatherOptions : IValidatableObject
{
    public const string SectionName = "Weather";

    /// <summary>Master switch for the scheduled job.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>"OpenMeteo" (real data) or "Fake" (generated data, works offline).</summary>
    [Required]
    [RegularExpression("^(OpenMeteo|Fake)$", ErrorMessage = "Weather:Provider must be 'OpenMeteo' or 'Fake'.")]
    public string Provider { get; set; } = "OpenMeteo";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = "https://api.open-meteo.com/";

    /// <summary>Minutes between scheduled runs.</summary>
    [Range(5, 1440)]
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>Run once as soon as the Worker starts (do not wait for the first interval).</summary>
    public bool RunOnStartup { get; set; } = true;

    /// <summary>How many days of hourly forecast to request.</summary>
    [Range(1, 7)]
    public int ForecastDays { get; set; } = 3;

    /// <summary>How many locations are fetched at the same time (be gentle with the provider).</summary>
    [Range(1, 16)]
    public int MaxParallelLocations { get; set; } = 4;

    /// <summary>Max time for one provider call INCLUDING all retries.</summary>
    [Range(5, 300)]
    public int TotalTimeoutSeconds { get; set; } = 60;

    /// <summary>Max time for ONE HTTP attempt.</summary>
    [Range(1, 120)]
    public int AttemptTimeoutSeconds { get; set; } = 10;

    /// <summary>Extra attempts after the first one fails (0 = no retry).</summary>
    [Range(0, 10)]
    public int RetryCount { get; set; } = 3;

    /// <summary>First retry delay; it doubles each time (+ random jitter). Tests set 0 to run fast.</summary>
    [Range(0, 60)]
    public int RetryBaseDelaySeconds { get; set; } = 2;

    /// <summary>Weather older than this is "stale": treated as UNKNOWN, never as safe.</summary>
    [Range(10, 10080)]
    public int StaleAfterMinutes { get; set; } = 360;

    /// <summary>Rules that involve two settings at once.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AttemptTimeoutSeconds > TotalTimeoutSeconds)
        {
            yield return new ValidationResult(
                "Weather:AttemptTimeoutSeconds must not be greater than Weather:TotalTimeoutSeconds.",
                [nameof(AttemptTimeoutSeconds), nameof(TotalTimeoutSeconds)]);
        }
    }
}
