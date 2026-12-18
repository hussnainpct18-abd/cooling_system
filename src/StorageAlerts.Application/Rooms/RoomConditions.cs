using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Rooms;

/// <summary>A product that is in a room right now (quantity above zero), with the range it needs.</summary>
public sealed record StockedProduct(
    int ProductId,
    string Name,
    decimal MinTempC,
    decimal MaxTempC,
    decimal MinHumidityPct,
    decimal MaxHumidityPct);

/// <summary>One edge of the effective range and who set it ("Room requirement" or a product's name).</summary>
/// <remarks><c>ProductId</c>: null when the room requirement itself sets this edge.</remarks>
public sealed record EffectiveBound(decimal Value, string Source, int? ProductId);

/// <summary>One side of a conflict: the room requirement or a product, with its full range.</summary>
public sealed record ConflictParty(string Name, int? ProductId, decimal Min, decimal Max);

/// <summary>Two needs that cannot both be met (e.g. Milk 2..8°C and Bananas 13..15°C).</summary>
/// <remarks>
/// <c>Measure</c>: "Temperature" or "Humidity".<br/>
/// <c>NeedsMore</c>: the party with the highest minimum.<br/>
/// <c>NeedsLess</c>: the party with the lowest maximum.<br/>
/// <c>Message</c>: the conflict in plain words, ready to show.
/// </remarks>
public sealed record RequirementConflictInfo(string Measure, ConflictParty NeedsMore, ConflictParty NeedsLess,
    string Message);

/// <summary>
/// The conditions a room must keep RIGHT NOW and the outside weather it can handle.
/// Built by <see cref="RoomConditions.Calculate"/>; used by the rule engine AND by the API, so the frontend
/// never re-implements this logic.
/// </summary>
public sealed record EffectiveConditions(
    RoomRequirement Requirement,
    EffectiveBound MinTemp,
    EffectiveBound MaxTemp,
    EffectiveBound MinHumidity,
    EffectiveBound MaxHumidity,
    IReadOnlyList<StockedProduct> StricterProducts,
    IReadOnlyList<RequirementConflictInfo> Conflicts,
    decimal HeatLimitC,
    decimal ColdLimitC,
    decimal HumidityLimitPct,
    string HeatFormula,
    string ColdFormula,
    string HumidityFormula);

/// <summary>
/// The core calculation of Part 3, as PURE functions (unit-tested in RoomConditionsTests):
///
/// 1. Effective requirement = the room's current requirement made STRICTER by every product in stock:
///    the highest minimum and the lowest maximum win (temperature and humidity separately).
/// 2. If a minimum ends up above a maximum, the needs cannot all be met: a CONFLICT.
/// 3. Outside limits = what the room's equipment can handle:
///    heat limit = effective max + cooling capacity; cold limit = effective min - heating capacity;
///    humidity limit = effective max humidity + dehumidify capacity.
/// </summary>
public static class RoomConditions
{
    public const string RoomRequirementSource = "Room requirement";

    public static EffectiveConditions Calculate(Room room, RoomRequirement requirement,
        IEnumerable<StockedProduct> productsInStock)
    {
        var products = productsInStock.ToList();

        var minTemp = Strictest(requirement.MinTempC, products, p => p.MinTempC, takeHighest: true);
        var maxTemp = Strictest(requirement.MaxTempC, products, p => p.MaxTempC, takeHighest: false);
        var minHumidity = Strictest(requirement.MinHumidityPct, products, p => p.MinHumidityPct, takeHighest: true);
        var maxHumidity = Strictest(requirement.MaxHumidityPct, products, p => p.MaxHumidityPct, takeHighest: false);

        var stricterIds = new[] { minTemp, maxTemp, minHumidity, maxHumidity }
            .Where(b => b.ProductId is not null)
            .Select(b => b.ProductId!.Value)
            .ToHashSet();

        var conflicts = new List<RequirementConflictInfo>();
        if (minTemp.Value > maxTemp.Value)
        {
            conflicts.Add(Conflict("Temperature", minTemp, maxTemp, requirement, products, isTemperature: true));
        }
        if (minHumidity.Value > maxHumidity.Value)
        {
            conflicts.Add(Conflict("Humidity", minHumidity, maxHumidity, requirement, products, isTemperature: false));
        }

        var heatLimit = maxTemp.Value + room.CoolingCapacityC;
        var coldLimit = minTemp.Value - room.HeatingCapacityC;
        var humidityLimit = maxHumidity.Value + room.DehumidifyCapacityPct;

        return new EffectiveConditions(
            requirement, minTemp, maxTemp, minHumidity, maxHumidity,
            products.Where(p => stricterIds.Contains(p.ProductId)).ToList(),
            conflicts,
            heatLimit, coldLimit, humidityLimit,
            $"Heat limit {Units.C(heatLimit)} = max {Units.C(maxTemp.Value)} ({Who(maxTemp)}) + cooling capacity {Units.C(room.CoolingCapacityC)}.",
            $"Cold limit {Units.C(coldLimit)} = min {Units.C(minTemp.Value)} ({Who(minTemp)}) - heating capacity {Units.C(room.HeatingCapacityC)}.",
            $"Humidity limit {Units.P(humidityLimit)} = max {Units.P(maxHumidity.Value)} ({Who(maxHumidity)}) + dehumidify capacity {Units.P(room.DehumidifyCapacityPct)}.");
    }

    /// <summary>
    /// The worst forecast hour per family in the window, compared with the room's outside limits
    /// ("next risk" on the room page). Forecast hours must already be limited to the window.
    /// </summary>
    public static IReadOnlyList<RiskItem> NextRisk(EffectiveConditions c, IReadOnlyList<WeatherReading> forecast)
    {
        if (forecast.Count == 0)
        {
            return [];
        }

        var hottest = forecast.MaxBy(f => f.TemperatureC)!;
        var coldest = forecast.MinBy(f => f.TemperatureC)!;
        var wettest = forecast.MaxBy(f => f.HumidityPct)!;

        return
        [
            Risk(ConditionFamily.Heat, "Temperature", "°C", hottest, hottest.TemperatureC, c.HeatLimitC,
                c.HeatLimitC - hottest.TemperatureC, $"Highest forecast {Units.C(hottest.TemperatureC)}, heat limit {Units.C(c.HeatLimitC)}"),
            Risk(ConditionFamily.Cold, "Temperature", "°C", coldest, coldest.TemperatureC, c.ColdLimitC,
                coldest.TemperatureC - c.ColdLimitC, $"Lowest forecast {Units.C(coldest.TemperatureC)}, cold limit {Units.C(c.ColdLimitC)}"),
            Risk(ConditionFamily.Humidity, "Humidity", "%", wettest, wettest.HumidityPct, c.HumidityLimitPct,
                c.HumidityLimitPct - wettest.HumidityPct, $"Highest forecast {Units.P(wettest.HumidityPct)}, humidity limit {Units.P(c.HumidityLimitPct)}")
        ];
    }

    private static RiskItem Risk(ConditionFamily family, string measure, string unit, WeatherReading reading,
        decimal value, decimal limit, decimal headroom, string text) =>
        new(family, measure, unit, value, reading.ValidAtUtc, reading.Id, limit, headroom, headroom < 0,
            headroom < 0 ? text + " (beyond the limit)." : $"{text} ({Units.Q(headroom)} {unit} to spare).");

    /// <summary>The strictest value of one edge: the room's own value, unless a product needs a tighter one.</summary>
    private static EffectiveBound Strictest(decimal roomValue, List<StockedProduct> products,
        Func<StockedProduct, decimal> edge, bool takeHighest)
    {
        var bound = new EffectiveBound(roomValue, RoomRequirementSource, null);
        foreach (var p in products)
        {
            var value = edge(p);
            // Strictly tighter only: on a tie the room requirement keeps the credit.
            if (takeHighest ? value > bound.Value : value < bound.Value)
            {
                bound = new EffectiveBound(value, p.Name, p.ProductId);
            }
        }
        return bound;
    }

    private static RequirementConflictInfo Conflict(string measure, EffectiveBound high, EffectiveBound low,
        RoomRequirement requirement, List<StockedProduct> products, bool isTemperature)
    {
        var more = Party(high, requirement, products, isTemperature);
        var less = Party(low, requirement, products, isTemperature);
        string Range(ConflictParty p) => isTemperature ? Units.RangeC(p.Min, p.Max) : Units.RangeP(p.Min, p.Max);

        var message = more.ProductId is not null && less.ProductId is not null
            ? $"These products can't be stored together: {less.Name} needs {Range(less)}, {more.Name} needs {Range(more)}."
            : more.ProductId is not null
                ? $"{more.Name} needs {Range(more)}, but the room requirement is {Range(less)}."
                : $"{less.Name} needs {Range(less)}, but the room requirement is {Range(more)}.";

        return new RequirementConflictInfo(measure, more, less, message);
    }

    private static ConflictParty Party(EffectiveBound bound, RoomRequirement r, List<StockedProduct> products,
        bool isTemperature)
    {
        if (bound.ProductId is null)
        {
            return isTemperature
                ? new ConflictParty(RoomRequirementSource, null, r.MinTempC, r.MaxTempC)
                : new ConflictParty(RoomRequirementSource, null, r.MinHumidityPct, r.MaxHumidityPct);
        }

        var p = products.First(x => x.ProductId == bound.ProductId);
        return isTemperature
            ? new ConflictParty(p.Name, p.ProductId, p.MinTempC, p.MaxTempC)
            : new ConflictParty(p.Name, p.ProductId, p.MinHumidityPct, p.MaxHumidityPct);
    }

    private static string Who(EffectiveBound b) => b.ProductId is null ? "room requirement" : b.Source;
}

/// <summary>The worst forecast hour of one family compared with the room's outside limit.</summary>
/// <remarks>
/// <c>Headroom</c>: how far the worst value stays inside the limit (negative = beyond it).<br/>
/// <c>ExceedsLimit</c>: true when the forecast goes beyond the limit.<br/>
/// <c>Text</c>: the comparison in plain words.
/// </remarks>
public sealed record RiskItem(
    ConditionFamily Family,
    string Measure,
    string Unit,
    decimal WorstValue,
    DateTime WorstAtUtc,
    long ReadingId,
    decimal Limit,
    decimal Headroom,
    bool ExceedsLimit,
    string Text);
