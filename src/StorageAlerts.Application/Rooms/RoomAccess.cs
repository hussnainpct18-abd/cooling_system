using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;

namespace StorageAlerts.Application.Rooms;

/// <summary>
/// "May this user work with this room?" in ONE place, used by the room, requirement and stock use cases.
/// Room operators may only see and use the rooms assigned to them (user_room_assignments);
/// regional managers and administrators may use every room. Writes that need a role
/// (e.g. Administrator) are checked by [Authorize] on the controller, not here.
/// </summary>
public sealed class RoomAccess
{
    private readonly IRoomRepository _rooms;
    private readonly IUserRepository _users;

    public RoomAccess(IRoomRepository rooms, IUserRepository users)
    {
        _rooms = rooms;
        _users = users;
    }

    /// <summary>The room if it exists (404 otherwise) and the user may use it (403 otherwise).</summary>
    public async Task<ServiceResult<RoomRecord>> GetAsync(int roomId, Actor actor, CancellationToken ct)
    {
        var room = await _rooms.GetAsync(roomId, ct);
        if (room is null)
        {
            return ServiceResult<RoomRecord>.NotFound($"Room with id {roomId} was not found.");
        }

        if (actor.IsLimitedToAssignedRooms
            && !(await _users.GetAssignedRoomIdsAsync(actor.UserId, ct)).Contains(roomId))
        {
            return ServiceResult<RoomRecord>.Forbidden(
                $"You are not assigned to room {room.Room.Code}. Ask an administrator to assign you.");
        }

        return ServiceResult<RoomRecord>.Success(room);
    }

    /// <summary>The room ids the user may see, or null when the user may see every room.</summary>
    public async Task<IReadOnlyCollection<int>?> VisibleRoomIdsAsync(Actor actor, CancellationToken ct) =>
        actor.IsLimitedToAssignedRooms ? await _users.GetAssignedRoomIdsAsync(actor.UserId, ct) : null;
}
