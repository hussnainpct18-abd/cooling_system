namespace StorageAlerts.Domain.Enums;

/// <summary>
/// What a user may do. Stored as TEXT in the MySQL ENUM column "users.role" and written into the
/// JWT "role" claim, so the names must match the SQL exactly.
/// </summary>
public enum UserRole
{
    /// <summary>Looks after rooms; may read data and acknowledge alerts.</summary>
    RoomOperator,

    /// <summary>Responsible for a region; may also resolve alerts.</summary>
    RegionalManager,

    /// <summary>Manages master data and settings; may resolve alerts, trigger weather and evaluation runs, use the demo tool.</summary>
    Administrator
}
