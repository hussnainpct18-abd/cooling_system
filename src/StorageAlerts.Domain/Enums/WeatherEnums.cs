namespace StorageAlerts.Domain.Enums;

// These names are stored as TEXT in MySQL ENUM columns, so they must match the SQL exactly.
// (Repositories always write them with .ToString(), never as numbers.)

/// <summary>Was the reading measured now, or predicted for a future hour?</summary>
public enum ReadingType
{
    Observation,
    Forecast
}

/// <summary>Who started a weather fetch run.</summary>
public enum FetchTriggerType
{
    Scheduled,
    Manual,
    /// <summary>A reading entered with the demo tool (POST /api/demo/weather-readings).</summary>
    Simulated
}

/// <summary>Outcome of a weather fetch run.</summary>
public enum FetchRunStatus
{
    /// <summary>Still in progress.</summary>
    Running,
    /// <summary>Every location succeeded.</summary>
    Succeeded,
    /// <summary>Some locations succeeded, some failed.</summary>
    PartialFailure,
    /// <summary>No location succeeded (or the run itself crashed).</summary>
    Failed,
    /// <summary>Not started because another run held the lock.</summary>
    Skipped
}
