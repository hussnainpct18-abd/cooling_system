namespace StorageAlerts.Application.Common;

/// <summary>
/// Thrown by a repository when the database rejects a row because of a UNIQUE constraint.
/// The repository translates the MySQL-specific error into this exception, so the
/// Application layer never needs to know about MySQL.
/// </summary>
public class DuplicateEntityException : Exception
{
    public DuplicateEntityException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
