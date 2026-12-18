using FluentValidation;
using StorageAlerts.Application.Common;

namespace StorageAlerts.Application.Stock;

public sealed class RecordMovementRequestValidator : AbstractValidator<RecordMovementRequest>
{
    public RecordMovementRequestValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0).WithMessage("Choose a product.");
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.Quantity).GreaterThan(0m).WithMessage("Quantity must be more than 0.")
            .LessThanOrEqualTo(1_000_000_000m)
            .Must(q => decimal.Round(q, 3) == q).WithMessage("Use at most 3 decimals.");
        RuleFor(x => x.Reference).MaximumLength(200);
    }
}

public sealed class StockMovementQueryValidator : AbstractValidator<StockMovementQuery>
{
    public StockMovementQueryValidator()
    {
        Include(new PagedQueryValidator<StockMovementQuery>());
        RuleFor(x => x.Direction).IsInEnum().When(x => x.Direction is not null);
        RuleFor(x => x.ToUtc).GreaterThan(x => x.FromUtc!.Value)
            .When(x => x.FromUtc is not null && x.ToUtc is not null)
            .WithMessage("'To' must be after 'From'.");
    }
}
