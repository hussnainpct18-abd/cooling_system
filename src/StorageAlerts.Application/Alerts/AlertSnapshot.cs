using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Alerts;

/// <summary>The room's limits as they were when the alert was raised.</summary>
/// <remarks>
/// Since Part 3 the temperature / humidity values are the EFFECTIVE range (room requirement made stricter by
/// the products in stock). The fields added in Part 3 are null in snapshots of older alerts.<br/>
/// <c>StricterBy</c>: the products that made the range stricter (empty = the room requirement alone).<br/>
/// <c>RequirementId</c>: the room_requirements row that applied.
/// </remarks>
public sealed record RoomSnapshot(
    string Code,
    string Name,
    decimal MinTempC,
    decimal MaxTempC,
    decimal MaxHumidityPct,
    decimal CoolingCapacityC,
    decimal? MinHumidityPct = null,
    decimal? HeatingCapacityC = null,
    decimal? DehumidifyCapacityPct = null,
    IReadOnlyList<string>? StricterBy = null,
    int? RequirementId = null);

/// <summary>
/// "Why it fired", stored as JSON in alerts.snapshot_json when the alert is raised and never changed.
/// The frontend builds its "Why it fired" panel ONLY from this object.
/// </summary>
/// <remarks>
/// <c>Measure</c>: What was compared: "Temperature", "Humidity" or "DataAge".<br/>
/// <c>Unit</c>: "°C", "%" or "min".<br/>
/// <c>Value</c>: The triggering value (null for StaleData when the city was never fetched).<br/>
/// <c>Limit</c>: The limit it was compared with.<br/>
/// <c>CriticalLimit</c>: Where Critical starts (null if the rule has no Critical level).<br/>
/// <c>Comparison</c>: "Above" or "Below".<br/>
/// <c>MarginC</c>: The margin of the rule (alert_rules.margin) at that moment, or null.<br/>
/// <c>Formula</c>: How the limit was calculated, in words.<br/>
/// <c>Explanation</c>: One sentence, also stored as alerts.summary.<br/>
/// </remarks>
public sealed record AlertSnapshot(
    string RuleCode,
    ConditionFamily Family,
    AlertSeverity Severity,
    string Measure,
    string Unit,
    decimal? Value,
    decimal Limit,
    decimal? CriticalLimit,
    string Comparison,
    decimal? MarginC,
    string Formula,
    string Explanation,
    ReadingType? ReadingType,
    DateTime? ReadingValidAtUtc,
    RoomSnapshot Room,
    DateTime EvaluatedAtUtc);
