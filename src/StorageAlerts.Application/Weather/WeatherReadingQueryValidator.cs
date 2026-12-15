using FluentValidation;
using StorageAlerts.Application.Common;

namespace StorageAlerts.Application.Weather;

/// <summary>Paging rules (inherited) + a sensible date range.</summary>
public sealed class WeatherReadingQueryValidator : PagedQueryValidator<WeatherReadingQuery>
{
    public WeatherReadingQueryValidator()
    {
        RuleFor(x => x.FromUtc)
            .LessThanOrEqualTo(x => x.ToUtc)
            .When(x => x.FromUtc.HasValue && x.ToUtc.HasValue)
            .WithMessage("fromUtc must be earlier than or equal to toUtc.");
    }
}
