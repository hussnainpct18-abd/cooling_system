using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using StorageAlerts.Infrastructure.Weather.OpenMeteo;

namespace StorageAlerts.Tests.Weather;

/// <summary>
/// Parses TestData/open-meteo-sample.json (a real response shape) with a FIXED "now" of
/// 2026-12-14 10:30 UTC. The file has 24 hourly values (00:00-23:00 UTC) with these traps:
/// 12:00 temperature null, 13:00 humidity null, 14:00 temperature 75 C, 15:00 humidity 140 %.
/// </summary>
public class OpenMeteoParserTests
{
    private static readonly DateTime FixedNowUtc = new(2026, 12, 14, 10, 30, 0, DateTimeKind.Utc);

    private static string SampleJson() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "open-meteo-sample.json"));

    private static StorageAlerts.Application.Weather.ProviderWeatherResult Parse() =>
        OpenMeteoParser.Parse(SampleJson(), FixedNowUtc, NullLogger.Instance);

    [Fact]
    public void Parse_UnixTimes_BecomeCorrectUtcDateTimes()
    {
        var result = Parse();

        Assert.NotNull(result.Observation);
        Assert.Equal(new DateTime(2026, 12, 14, 10, 30, 0, DateTimeKind.Utc), result.Observation!.ValidAtUtc);
        Assert.Equal(DateTimeKind.Utc, result.Observation.ValidAtUtc.Kind);
        Assert.Equal(23.3m, result.Observation.TemperatureC);
        Assert.Equal(62m, result.Observation.HumidityPct);
        Assert.All(result.Forecasts, f => Assert.Equal(DateTimeKind.Utc, f.ValidAtUtc.Kind));
        Assert.Equal("open-meteo", result.ProviderName);
    }

    [Fact]
    public void Parse_PastForecastHours_AreDropped()
    {
        var result = Parse();

        // 00:00-09:00 are in the past. 10:00 (the current hour) is kept.
        Assert.All(result.Forecasts, f => Assert.True(f.ValidAtUtc >= new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc), result.Forecasts[0].ValidAtUtc);
    }

    [Fact]
    public void Parse_NullValues_AreSkipped()
    {
        var hours = Parse().Forecasts.Select(f => f.ValidAtUtc.Hour).ToList();

        Assert.DoesNotContain(12, hours); // temperature null
        Assert.DoesNotContain(13, hours); // humidity null
    }

    [Fact]
    public void Parse_ImpossibleValues_AreRejected()
    {
        var result = Parse();
        var hours = result.Forecasts.Select(f => f.ValidAtUtc.Hour).ToList();

        Assert.DoesNotContain(14, hours); // 75 C
        Assert.DoesNotContain(15, hours); // 140 %
        // 10:00-23:00 = 14 hours, minus the 4 bad ones = 10 forecasts.
        Assert.Equal(10, result.Forecasts.Count);
    }

    [Fact]
    public void BuildUrl_UsesDecimalPoint_EvenOnACommaCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // German writes 24,8607
            var url = OpenMeteoWeatherProvider.BuildUrl(24.8607, 67.0011, 3);

            Assert.Contains("latitude=24.8607&longitude=67.0011", url);
            Assert.Contains("timezone=GMT&timeformat=unixtime", url);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
