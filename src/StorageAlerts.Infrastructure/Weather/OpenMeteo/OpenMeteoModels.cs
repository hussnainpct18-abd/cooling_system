using System.Text.Json.Serialization;

namespace StorageAlerts.Infrastructure.Weather.OpenMeteo;

// The SHAPE of Open-Meteo's JSON, and nothing else. Only the fields we ask for are modelled.
// Because we call it with timeformat=unixtime, every "time" is UTC seconds since 1970.
// These types never leave Infrastructure: the parser turns them into ProviderWeatherResult.

/// <summary>Top level of the /v1/forecast response.</summary>
public sealed record OpenMeteoResponse(
    [property: JsonPropertyName("current")] OpenMeteoCurrent? Current,
    [property: JsonPropertyName("hourly")] OpenMeteoHourly? Hourly);

/// <summary>"current": one set of values at one time.</summary>
public sealed record OpenMeteoCurrent(
    [property: JsonPropertyName("time")] long Time,
    [property: JsonPropertyName("temperature_2m")] decimal? Temperature,
    [property: JsonPropertyName("relative_humidity_2m")] decimal? Humidity);

/// <summary>"hourly": three PARALLEL arrays. Index i of each array belongs to the same hour.</summary>
public sealed record OpenMeteoHourly(
    [property: JsonPropertyName("time")] long[] Time,
    [property: JsonPropertyName("temperature_2m")] decimal?[] Temperature,
    [property: JsonPropertyName("relative_humidity_2m")] decimal?[] Humidity);
