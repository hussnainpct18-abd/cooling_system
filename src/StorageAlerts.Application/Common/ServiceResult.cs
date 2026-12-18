namespace StorageAlerts.Application.Common;

/// <summary>The possible outcomes of a service call.</summary>
public enum ResultStatus
{
    Success,
    NotFound,
    Conflict,
    ValidationFailed,
    /// <summary>Not logged in / wrong credentials (HTTP 401).</summary>
    Unauthorized,
    /// <summary>Logged in, but this user may not do this to this item, e.g. a room not assigned to them (HTTP 403).</summary>
    Forbidden,
    /// <summary>Valid input that breaks a business rule, e.g. "stock cannot go below zero" (HTTP 422).</summary>
    BusinessRuleViolated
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
    public static ServiceResult Conflict(string error) => new(ResultStatus.Conflict, error, null);
    public static ServiceResult Forbidden(string error) => new(ResultStatus.Forbidden, error, null);
    public static ServiceResult BusinessRule(string error) => new(ResultStatus.BusinessRuleViolated, error, null);
    public static ServiceResult Invalid(IDictionary<string, string[]> errors) =>
        new(ResultStatus.ValidationFailed, null, errors);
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
    public static new ServiceResult<T> Conflict(string error) => new(ResultStatus.Conflict, default, error, null);
    public static ServiceResult<T> Unauthorized(string error) => new(ResultStatus.Unauthorized, default, error, null);
    public static new ServiceResult<T> Forbidden(string error) => new(ResultStatus.Forbidden, default, error, null);
    public static new ServiceResult<T> BusinessRule(string error) =>
        new(ResultStatus.BusinessRuleViolated, default, error, null);

    /// <summary>Copies a failed result of another type (e.g. an access check) into this type.</summary>
    public static ServiceResult<T> From(ServiceResult failed) =>
        new(failed.Status, default, failed.Error, failed.ValidationErrors);

    public static new ServiceResult<T> Invalid(IDictionary<string, string[]> errors) =>
        new(ResultStatus.ValidationFailed, default, null, errors);
}
