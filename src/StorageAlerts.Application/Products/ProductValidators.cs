using FluentValidation;

namespace StorageAlerts.Application.Products;

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.MinTempC).InclusiveBetween(-60m, 60m);
        RuleFor(x => x.MaxTempC).InclusiveBetween(-60m, 60m)
            .GreaterThan(x => x.MinTempC).WithMessage("Max temperature must be above min temperature.");
        RuleFor(x => x.MinHumidityPct).InclusiveBetween(0m, 100m);
        RuleFor(x => x.MaxHumidityPct).InclusiveBetween(0m, 100m)
            .GreaterThan(x => x.MinHumidityPct).WithMessage("Max humidity must be above min humidity.");
    }
}
