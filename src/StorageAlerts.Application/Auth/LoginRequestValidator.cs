using FluentValidation;

namespace StorageAlerts.Application.Auth;

/// <summary>Only checks that something was typed; the real check is the password hash.</summary>
public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(200);
    }
}
