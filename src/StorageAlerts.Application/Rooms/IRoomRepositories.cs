using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Rooms;

/// <summary>A room with its location's name and zone and its open alert counts (one SQL row).</summary>
public sealed record RoomRecord(
    Room Room,
    string LocationName,
    string TimeZone,
    int OpenCritical,
    int OpenWarning);

/// <summary>A requirement row with the name of the person who added it.</summary>
public sealed record RequirementRecord(RoomRequirement Requirement, string? CreatedByName);

/// <summary>Storage of rooms. Implemented with Dapper in Infrastructure.</summary>
public interface IRoomRepository
{
    /// <summary>The rooms the rule engine evaluates: not deleted, status Active, in an active location.</summary>
    Task<IReadOnlyList<Room>> GetEvaluableAsync(CancellationToken ct);

    /// <summary>Rooms matching the filters; <paramref name="onlyIds"/> limits the list (an operator's rooms).</summary>
    Task<IReadOnlyList<RoomRecord>> SearchAsync(RoomQuery query, IReadOnlyCollection<int>? onlyIds,
        CancellationToken ct);

    /// <summary>One room, also when deactivated.</summary>
    Task<RoomRecord?> GetAsync(int id, CancellationToken ct);

    Task<Room?> GetByCodeAsync(string code, CancellationToken ct);

    /// <summary>Inserts the room and its first requirement in one transaction; returns the new room id.</summary>
    Task<int> CreateAsync(Room room, RoomRequirement firstRequirement, CancellationToken ct);

    Task<bool> UpdateAsync(Room room, CancellationToken ct);

    /// <summary>
    /// Sets status and active flag. When the room stops being evaluated (not Active, or deactivated), its open
    /// alerts are resolved as RoomNotOperational with a timeline event by <paramref name="userId"/>, in the
    /// same transaction. Returns how many alerts were resolved.
    /// </summary>
    Task<int> ChangeStatusAsync(int roomId, RoomStatus status, bool isActive, int userId, string note,
        DateTime nowUtc, CancellationToken ct);
}

/// <summary>Room requirement rows (append-only).</summary>
public interface IRoomRequirementRepository
{
    /// <summary>All rows of a room, newest effective date first.</summary>
    Task<IReadOnlyList<RequirementRecord>> GetHistoryAsync(int roomId, CancellationToken ct);

    /// <summary>The row that applies at <paramref name="atUtc"/>: the newest with effective_from_utc &lt;= atUtc.</summary>
    Task<RequirementRecord?> GetCurrentAsync(int roomId, DateTime atUtc, CancellationToken ct);

    /// <summary>The row that applies at <paramref name="atUtc"/> for every room (key = room id).</summary>
    Task<IReadOnlyDictionary<int, RoomRequirement>> GetCurrentForAllAsync(DateTime atUtc, CancellationToken ct);

    /// <summary>Adds a row; throws DuplicateEntityException if the room already has one with the same start.</summary>
    Task<int> AddAsync(RoomRequirement requirement, CancellationToken ct);
}
