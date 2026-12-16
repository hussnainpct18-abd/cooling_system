namespace StorageAlerts.Application.Common;

// Services normally return a ServiceResult for expected outcomes (not found, duplicate, invalid).
// These exceptions are for the rare case where a result cannot be returned, for example deep inside
// a helper or a background job. GlobalExceptionHandler turns each one into the right HTTP status,
// so even then the client gets a clean ProblemDetails instead of a 500.

/// <summary>The thing that was asked for does not exist. Becomes HTTP 404.</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message)
    {
    }
}

/// <summary>
/// The request clashes with the current state of the data (duplicate key, someone else changed the
/// row first). Becomes HTTP 409.
/// </summary>
public class ConflictException : Exception
{
    public ConflictException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}

/// <summary>
/// The input is well-formed but breaks a business rule (e.g. "stock cannot go below zero").
/// Becomes HTTP 422 Unprocessable Entity.
/// </summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message)
    {
    }
}
