using System.Globalization;

namespace StorageAlerts.Application.Common;

/// <summary>
/// How numbers are written in texts the API builds (formulas, explanations). Invariant culture:
/// "34.5°C", never "34,5°C", whatever the server's language.
/// </summary>
public static class Units
{
    public static string C(decimal value) => value.ToString("0.#", CultureInfo.InvariantCulture) + "°C";

    public static string P(decimal value) => value.ToString("0.#", CultureInfo.InvariantCulture) + "%";

    /// <summary>"2..8°C"</summary>
    public static string RangeC(decimal min, decimal max) =>
        $"{min.ToString("0.#", CultureInfo.InvariantCulture)}..{C(max)}";

    /// <summary>"60..90%"</summary>
    public static string RangeP(decimal min, decimal max) =>
        $"{min.ToString("0.#", CultureInfo.InvariantCulture)}..{P(max)}";

    /// <summary>"12.5" (quantities, without trailing zeros)</summary>
    public static string Q(decimal value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
