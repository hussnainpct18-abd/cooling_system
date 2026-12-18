namespace StorageAlerts.Domain.Enums;

// Stored as TEXT in MySQL ENUM columns, so the names must match the SQL scripts exactly.

/// <summary>
/// The kind of problem. Alerts are deduplicated per room + family: one open Heat alert per room,
/// whatever rule (observed / forecast / near limit) fired it.
/// </summary>
public enum ConditionFamily
{
    Heat,
    Cold,
    Humidity,
    /// <summary>The city's weather is too old: the room's risk is UNKNOWN.</summary>
    StaleData,
    /// <summary>Reserved for Part 3 (products with conflicting requirements in one room). Not raised yet.</summary>
    RequirementConflict
}

/// <summary>Where an alert is in its life.</summary>
public enum AlertState
{
    Open,
    Acknowledged,
    Resolved
}

/// <summary>One entry of an alert's timeline (table alert_events).</summary>
public enum AlertEventType
{
    Raised,
    Escalated,
    Acknowledged,
    Resolved
}

/// <summary>Why an alert was resolved.</summary>
public enum ResolutionReason
{
    /// <summary>A manager or administrator resolved it with a note.</summary>
    Manual,
    /// <summary>The system saw N clear checks in a row.</summary>
    ConditionCleared,
    /// <summary>Only forecasts ever triggered it, and it cleared before any observation confirmed it.</summary>
    ForecastDidNotOccur,
    /// <summary>The room was set to Maintenance / Offline or deactivated, so it is no longer evaluated.</summary>
    RoomNotOperational
}

/// <summary>What started a rule-engine run.</summary>
public enum EvaluationTrigger
{
    AfterFetch,
    Manual,
    Simulation
}

/// <summary>Outcome of a rule-engine run.</summary>
public enum EvaluationRunStatus
{
    Running,
    Succeeded,
    Failed,
    /// <summary>Not started because another evaluation held the lock.</summary>
    Skipped
}
