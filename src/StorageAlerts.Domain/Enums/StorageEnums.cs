namespace StorageAlerts.Domain.Enums;

// Stored as TEXT in MySQL ENUM columns, so the names must match the SQL scripts exactly.

/// <summary>Whether a room is in use. Only Active rooms are evaluated by the rule engine.</summary>
public enum RoomStatus
{
    Active,
    Maintenance,
    Offline
}

/// <summary>A stock movement adds to (In) or takes from (Out) a room's stock.</summary>
public enum StockDirection
{
    In,
    Out
}

/// <summary>Which reading an alert rule looks at. None = the rule does not use a weather reading.</summary>
public enum RuleSource
{
    Observation,
    Forecast,
    None
}
