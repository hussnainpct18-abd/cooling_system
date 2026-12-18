using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Common;

/// <summary>
/// Who is calling a use case: the signed-in user's id and role, taken from the JWT by the controller.
/// Services use it for rules the [Authorize] attribute cannot express, e.g. "an operator may only record
/// stock for the rooms assigned to them".
/// </summary>
public sealed record Actor(int UserId, UserRole Role)
{
    public bool IsAdministrator => Role == UserRole.Administrator;

    /// <summary>Operators are limited to their assigned rooms; managers and administrators are not.</summary>
    public bool IsLimitedToAssignedRooms => Role == UserRole.RoomOperator;
}
