using FluentValidation;
using StorageAlerts.Application.Common;

namespace StorageAlerts.Application.Alerts;

public sealed class AlertQueryValidator : PagedQueryValidator<AlertQuery>
{
    public AlertQueryValidator()
    {
        RuleFor(x => x.RaisedFromUtc)
            .LessThanOrEqualTo(x => x.RaisedToUtc)
            .When(x => x.RaisedFromUtc.HasValue && x.RaisedToUtc.HasValue)
            .WithMessage("raisedFromUtc must be earlier than or equal to raisedToUtc.");
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public sealed class AcknowledgeAlertRequestValidator : AbstractValidator<AcknowledgeAlertRequest>
{
    public const int MaxNoteLength = 500;

    public AcknowledgeAlertRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(MaxNoteLength);
    }
}

public sealed class ResolveAlertRequestValidator : AbstractValidator<ResolveAlertRequest>
{
    public ResolveAlertRequestValidator()
    {
        RuleFor(x => x.Note)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("A note is required to resolve an alert.")
            .MaximumLength(AcknowledgeAlertRequestValidator.MaxNoteLength);
    }
}

/// <summary>Only the paging rules.</summary>
public sealed class EvaluationRunQueryValidator : PagedQueryValidator<EvaluationRunQuery>;
