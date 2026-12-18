using FluentValidation;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Users;

/// <summary>Password rule, written once.</summary>
public static class PasswordRules
{
    public const int MinLength = 10;

    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(MinLength).WithMessage($"Use at least {MinLength} characters.")
            .MaximumLength(128)
            .Must(p => p.Any(char.IsLetter) && p.Any(char.IsDigit))
            .WithMessage("Use at least one letter and one digit.");
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().Length(3, 50)
            .Matches("^[A-Za-z0-9._-]+$").WithMessage("Use letters, digits, '.', '_' or '-' only.");
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.RoomIds).Empty().When(x => x.Role != UserRole.RoomOperator)
            .WithMessage("Only room operators are assigned to rooms (managers and administrators see every room).");
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.RoomIds).Empty().When(x => x.Role != UserRole.RoomOperator)
            .WithMessage("Only room operators are assigned to rooms (managers and administrators see every room).");
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.NewPassword).StrongPassword();
    }
}
