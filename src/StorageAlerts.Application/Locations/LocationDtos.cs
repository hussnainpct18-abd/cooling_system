namespace StorageAlerts.Application.Locations;

// DTO = Data Transfer Object: the shape of data that crosses the API boundary.
// We never expose the Domain entity directly, so the database shape and the API shape
// can change independently.

/// <summary>Fields shared by the create and update requests (lets one validator check both).</summary>
public interface ILocationRequest
{
    string Name { get; }
    string CountryCode { get; }
    decimal Latitude { get; }
    decimal Longitude { get; }
    string TimeZone { get; }
}

/// <summary>Body for POST /api/locations.</summary>
public sealed record CreateLocationRequest : ILocationRequest
{
    /// <summary>City or site name, max 100 characters. Example: "Karachi".</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Two-letter ISO country code. Example: "PK".</summary>
    public string CountryCode { get; init; } = string.Empty;

    /// <summary>Between -90 and 90. Example: 24.8607.</summary>
    public decimal Latitude { get; init; }

    /// <summary>Between -180 and 180. Example: 67.0011.</summary>
    public decimal Longitude { get; init; }

    /// <summary>IANA time zone id. Example: "Asia/Karachi".</summary>
    public string TimeZone { get; init; } = string.Empty;
}

/// <summary>Body for PUT /api/locations/{id}. Replaces all editable fields.</summary>
public sealed record UpdateLocationRequest : ILocationRequest
{
    /// <summary>City or site name, max 100 characters.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Two-letter ISO country code.</summary>
    public string CountryCode { get; init; } = string.Empty;

    /// <summary>Between -90 and 90.</summary>
    public decimal Latitude { get; init; }

    /// <summary>Between -180 and 180.</summary>
    public decimal Longitude { get; init; }

    /// <summary>IANA time zone id.</summary>
    public string TimeZone { get; init; } = string.Empty;

    /// <summary>Optional: true reactivates a deactivated location, false deactivates it. Empty = unchanged.</summary>
    public bool? IsActive { get; init; }
}

/// <summary>A location as returned by the API. All times are UTC (they end with "Z").</summary>
public sealed record LocationResponse(
    int Id,
    string Name,
    string CountryCode,
    decimal Latitude,
    decimal Longitude,
    string TimeZone,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
