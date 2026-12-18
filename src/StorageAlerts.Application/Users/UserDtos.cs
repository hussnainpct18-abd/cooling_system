using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Users;

/// <summary>A room assigned to a user.</summary>
public sealed record AssignedRoom(int Id, string Code, string Name);

/// <summary>A user as shown to an Administrator. The password hash is never returned.</summary>
public sealed record UserResponse(
    int Id,
    string Username,
    string DisplayName,
    UserRole Role,
    bool IsActive,
    IReadOnlyList<AssignedRoom> AssignedRooms,
    DateTime CreatedAtUtc);

/// <summary>Body for POST /api/users.</summary>
public sealed record CreateUserRequest
{
    /// <summary>Login name: 3-50 letters, digits, '.', '_' or '-'.</summary>
    public string Username { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;
    public UserRole Role { get; init; }

    /// <summary>Temporary password (10-128 characters, at least one letter and one digit). Never returned.</summary>
    public string Password { get; init; } = string.Empty;

    /// <summary>Rooms a RoomOperator works in. Must be empty for other roles (they see every room).</summary>
    public IReadOnlyList<int> RoomIds { get; init; } = [];
}

/// <summary>Body for PUT /api/users/{id}.</summary>
public sealed record UpdateUserRequest
{
    public string DisplayName { get; init; } = string.Empty;
    public UserRole Role { get; init; }
    public bool IsActive { get; init; } = true;
    public IReadOnlyList<int> RoomIds { get; init; } = [];
}

/// <summary>Body for POST /api/users/{id}/reset-password.</summary>
public sealed record ResetPasswordRequest
{
    public string NewPassword { get; init; } = string.Empty;
}
