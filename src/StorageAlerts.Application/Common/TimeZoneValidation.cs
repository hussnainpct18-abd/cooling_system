namespace StorageAlerts.Application.Common;

/// <summary>Helper used by validators to check time zone ids.</summary>
public static class TimeZoneValidation
{
    /// <summary>
    /// True when <paramref name="timeZoneId"/> is a real IANA zone such as "Asia/Karachi".
    /// 1) TryFindSystemTimeZoneById: the zone exists on this machine.
    /// 2) TryConvertIanaIdToWindowsId: the id is an IANA id (rejects Windows ids like
    ///    "Pakistan Standard Time", which .NET would otherwise also accept).
    /// </summary>
    public static bool IsValidIanaTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _)
               && TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out _);
    }
}
