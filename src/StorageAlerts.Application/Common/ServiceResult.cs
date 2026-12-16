namespace StorageAlerts.Application.Common;

/// <summary>The possible outcomes of a service call.</summary>
public enum ResultStatus
{
    Success,
    NotFound,
    Conflict,
    ValidationFailed,
    /// <summary>Not logged in / wrong credentials (HTTP 401).</summary>
    Unauthorized
}

/// <summary>
/// What a service method returns instead of throwing exceptions for normal business
/// outcomes (not found, duplicate, invalid input). The controller turns the Status
/// into an HTTP status code. This keeps HTTP knowledge OUT of the Application layer.
/// </summary>
public class ServiceResult
{
    protected ServiceResult(ResultStatus status, string? error, IDictionary<string, string[]>? validationErrors)
    {
        Status = status;
        Error = error;
        ValidationErrors = validationErrors ?? new Dictionary<string, string[]>();
    }

    public ResultStatus Status { get; }

    /// <summary>Human-readable message for NotFound / Conflict.</summary>
    public string? Error { get; }

    /// <summary>Field name -> error messages. Filled only when Status is ValidationFailed.</summary>
    public IDictionary<string, string[]> ValidationErrors { get; }

    public bool IsSuccess => Status == ResultStatus.Success;

    public static ServiceResult Success() => new(ResultStatus.Success, null, null);
    public static ServiceResult NotFound(string error) => new(ResultStatus.NotFound, error, null);
}

/// <summary>A <see cref="ServiceResult"/> that also carries a value when it succeeds.</summary>
public class ServiceResult<T> : ServiceResult
{
    private ServiceResult(ResultStatus status, T? value, string? error, IDictionary<string, string[]>? validationErrors)
        : base(status, error, validationErrors)
    {
        Value = value;
    }

    public T? Value { get; }

    public static ServiceResult<T> Success(T value) => new(ResultStatus.Success, value, null, null);
    public static new ServiceResult<T> NotFound(string error) => new(ResultStatus.NotFound, default, error, null);
    public static ServiceResult<T> Conflict(string error) => new(ResultStatus.Conflict, default, error, null);
    public static ServiceResult<T> Unauthorized(string error) => new(ResultStatus.Unauthorized, default, error, null);
    public static ServiceResult<T> Invalid(IDictionary<string, string[]> errors) =>
        new(ResultStatus.ValidationFailed, default, null, errors);
}
