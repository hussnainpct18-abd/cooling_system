using FluentValidation;
using StorageAlerts.Application.Common;

namespace StorageAlerts.Application.Locations;

/// <summary>
/// Validation rules shared by create and update. Generic so both request types reuse
/// exactly the same rules (written once, tested once).
/// </summary>
public abstract class LocationRequestValidator<T> : AbstractValidator<T> where T : ILocationRequest
{
    protected LocationRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.CountryCode)
            .NotEmpty()
            .Matches("^[A-Za-z]{2}$").WithMessage("Country code must be exactly 2 letters, e.g. 'PK'.");

        RuleFor(x => x.Latitude)
            .InclusiveBetween(-90m, 90m);

        RuleFor(x => x.Longitude)
            .InclusiveBetween(-180m, 180m);

        RuleFor(x => x.TimeZone)
            .NotEmpty()
            .Must(TimeZoneValidation.IsValidIanaTimeZone)
            .WithMessage("Time zone must be a valid IANA time zone, e.g. 'Asia/Karachi'.");
    }
}

public sealed class CreateLocationRequestValidator : LocationRequestValidator<CreateLocationRequest>
{
}

public sealed class UpdateLocationRequestValidator : LocationRequestValidator<UpdateLocationRequest>
{
}
