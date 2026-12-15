using FluentValidation.Results;

namespace StorageAlerts.Application.Common;

public static class ValidationExtensions
{
    /// <summary>FluentValidation errors -> "field name -> messages", the shape ServiceResult.Invalid expects.</summary>
    public static Dictionary<string, string[]> ToErrorDictionary(this ValidationResult validation) =>
        validation.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
}
