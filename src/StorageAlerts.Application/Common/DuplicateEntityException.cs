namespace StorageAlerts.Application.Common;

/// <summary>
/// Thrown by a repository when the database rejects a row because of a UNIQUE constraint.
/// The repository translates the MySQL-specific error into this exception, so the
/// Application layer never needs to know about MySQL.
/// It is a <see cref="ConflictException"/>, so if a service ever lets it escape, the API answers 409.
/// </summary>
public class DuplicateEntityException : ConflictException
{
    public DuplicateEntityException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
