using FluentValidation;
using StorageAlerts.Application.Auth;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Rooms;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Users;

public interface IUserService
{
    Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken ct);
    Task<ServiceResult<UserResponse>> CreateAsync(CreateUserRequest request, CancellationToken ct);
    Task<ServiceResult<UserResponse>> UpdateAsync(int id, UpdateUserRequest request, Actor actor, CancellationToken ct);
    Task<ServiceResult> ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken ct);
}

/// <summary>
/// User management for Administrators. Passwords go through the same IPasswordHasher as login and are
/// never returned or logged. An administrator cannot deactivate or demote THEMSELVES, so there is always
/// at least one active administrator (the one making the change).
/// Note: a deactivated user cannot log in again, but a token issued before stays valid until it expires.
/// </summary>
public sealed class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly IRoomRepository _rooms;
    private readonly IPasswordHasher _hasher;
    private readonly IValidator<CreateUserRequest> _createValidator;
    private readonly IValidator<UpdateUserRequest> _updateValidator;
    private readonly IValidator<ResetPasswordRequest> _passwordValidator;
    private readonly TimeProvider _clock;

    public UserService(IUserRepository users, IRoomRepository rooms, IPasswordHasher hasher,
        IValidator<CreateUserRequest> createValidator, IValidator<UpdateUserRequest> updateValidator,
        IValidator<ResetPasswordRequest> passwordValidator, TimeProvider clock)
    {
        _users = users;
        _rooms = rooms;
        _hasher = hasher;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _passwordValidator = passwordValidator;
        _clock = clock;
    }

    public async Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken ct)
    {
        var users = await _users.GetAllAsync(ct);
        var assignments = (await _users.GetAllAssignmentsAsync(ct)).ToLookup(a => a.UserId, a => a.RoomId);
        var rooms = await RoomNamesAsync(ct);
        return users.Select(u => ToResponse(u, assignments[u.Id], rooms)).ToList();
    }

    public async Task<ServiceResult<UserResponse>> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<UserResponse>.Invalid(validation.ToErrorDictionary());
        }

        var rooms = await RoomNamesAsync(ct);
        if (UnknownRooms(request.RoomIds, rooms) is { } roomError)
        {
            return ServiceResult<UserResponse>.Invalid(roomError);
        }

        var username = request.Username.Trim();
        if (await _users.GetByUsernameAsync(username, ct) is not null)
        {
            return ServiceResult<UserResponse>.Conflict($"The username '{username}' is already taken.");
        }

        var user = new User
        {
            Username = username,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = _hasher.Hash(request.Password),
            Role = request.Role,
            IsActive = true,
            CreatedAtUtc = _clock.GetUtcNow().UtcDateTime
        };

        try
        {
            user.Id = await _users.CreateAsync(user, ct);
        }
        catch (DuplicateEntityException)
        {
            return ServiceResult<UserResponse>.Conflict($"The username '{username}' is already taken.");
        }

        await _users.ReplaceAssignmentsAsync(user.Id, request.RoomIds.Distinct().ToList(), ct);
        return ServiceResult<UserResponse>.Success(ToResponse(user, request.RoomIds.Distinct(), rooms));
    }

    public async Task<ServiceResult<UserResponse>> UpdateAsync(int id, UpdateUserRequest request, Actor actor,
        CancellationToken ct)
    {
        var validation = await _updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<UserResponse>.Invalid(validation.ToErrorDictionary());
        }

        var user = await _users.GetByIdAsync(id, ct);
        if (user is null)
        {
            return ServiceResult<UserResponse>.NotFound($"User with id {id} was not found.");
        }

        if (id == actor.UserId && (!request.IsActive || request.Role != UserRole.Administrator))
        {
            return ServiceResult<UserResponse>.BusinessRule(
                "You cannot deactivate yourself or remove your own Administrator role. Ask another administrator.");
        }

        var rooms = await RoomNamesAsync(ct);
        if (UnknownRooms(request.RoomIds, rooms) is { } roomError)
        {
            return ServiceResult<UserResponse>.Invalid(roomError);
        }

        user.DisplayName = request.DisplayName.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        await _users.UpdateAsync(user, ct);
        var roomIds = request.RoomIds.Distinct().ToList();
        await _users.ReplaceAssignmentsAsync(id, roomIds, ct);
        return ServiceResult<UserResponse>.Success(ToResponse(user, roomIds, rooms));
    }

    public async Task<ServiceResult> ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken ct)
    {
        var validation = await _passwordValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult.Invalid(validation.ToErrorDictionary());
        }

        return await _users.SetPasswordHashAsync(id, _hasher.Hash(request.NewPassword), ct)
            ? ServiceResult.Success()
            : ServiceResult.NotFound($"User with id {id} was not found.");
    }

    private async Task<Dictionary<int, AssignedRoom>> RoomNamesAsync(CancellationToken ct) =>
        (await _rooms.SearchAsync(new RoomQuery { IncludeInactive = true }, null, ct))
        .ToDictionary(r => r.Room.Id, r => new AssignedRoom(r.Room.Id, r.Room.Code, r.Room.Name));

    private static Dictionary<string, string[]>? UnknownRooms(IEnumerable<int> ids, Dictionary<int, AssignedRoom> rooms)
    {
        var unknown = ids.Where(id => !rooms.ContainsKey(id)).ToList();
        return unknown.Count == 0
            ? null
            : new Dictionary<string, string[]> { ["RoomIds"] = [$"Unknown room id(s): {string.Join(", ", unknown)}."] };
    }

    private static UserResponse ToResponse(User u, IEnumerable<int> roomIds, Dictionary<int, AssignedRoom> rooms) =>
        new(u.Id, u.Username, u.DisplayName, u.Role, u.IsActive,
            roomIds.Where(rooms.ContainsKey).Select(id => rooms[id]).OrderBy(r => r.Code).ToList(), u.CreatedAtUtc);
}
