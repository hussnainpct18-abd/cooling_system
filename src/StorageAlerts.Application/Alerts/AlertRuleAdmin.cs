using FluentValidation;
using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Entities;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Alerts;

/// <summary>A rule's settings as shown on the Admin page.</summary>
/// <remarks>
/// <c>HasMargin</c> / <c>HasLookahead</c>: whether the rule uses a margin / lookahead (only those can be edited).<br/>
/// <c>UpdatedByName</c>: null until someone changes the rule.
/// </remarks>
public sealed record AlertRuleResponse(
    string Code,
    string Name,
    string Description,
    ConditionFamily Family,
    RuleSource Source,
    AlertSeverity Severity,
    decimal? Margin,
    int? LookaheadHours,
    bool HasMargin,
    bool HasLookahead,
    bool IsActive,
    DateTime? UpdatedAtUtc,
    string? UpdatedByName);

/// <summary>Body for PUT /api/alert-rules/{code}: the editable fields only.</summary>
public sealed record UpdateAlertRuleRequest
{
    public AlertSeverity Severity { get; init; }

    /// <summary>Required for rules that have a margin (0-30), empty for the others.</summary>
    public decimal? Margin { get; init; }

    /// <summary>Required for Forecast rules (1-168 hours), empty for the others.</summary>
    public int? LookaheadHours { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed class UpdateAlertRuleRequestValidator : AbstractValidator<UpdateAlertRuleRequest>
{
    public UpdateAlertRuleRequestValidator()
    {
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Margin).InclusiveBetween(0m, 30m).When(x => x.Margin is not null);
        RuleFor(x => x.LookaheadHours).InclusiveBetween(1, 168).When(x => x.LookaheadHours is not null);
    }
}

public interface IAlertRuleService
{
    Task<IReadOnlyList<AlertRuleResponse>> GetAllAsync(CancellationToken ct);

    Task<ServiceResult<AlertRuleResponse>> UpdateAsync(string code, UpdateAlertRuleRequest request, Actor actor,
        CancellationToken ct);
}

/// <summary>
/// Administrator editing of the rule settings. Changes apply to FUTURE evaluations only: every past alert
/// keeps the values it was raised with in its snapshot.
/// </summary>
public sealed class AlertRuleService : IAlertRuleService
{
    private readonly IAlertRuleRepository _rules;
    private readonly IValidator<UpdateAlertRuleRequest> _validator;
    private readonly TimeProvider _clock;

    public AlertRuleService(IAlertRuleRepository rules, IValidator<UpdateAlertRuleRequest> validator, TimeProvider clock)
    {
        _rules = rules;
        _validator = validator;
        _clock = clock;
    }

    public async Task<IReadOnlyList<AlertRuleResponse>> GetAllAsync(CancellationToken ct) =>
        (await _rules.GetAllAsync(ct)).Select(r => ToResponse(r.Rule, r.UpdatedByName)).ToList();

    public async Task<ServiceResult<AlertRuleResponse>> UpdateAsync(string code, UpdateAlertRuleRequest request,
        Actor actor, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ServiceResult<AlertRuleResponse>.Invalid(validation.ToErrorDictionary());
        }

        var rule = (await _rules.GetAllAsync(ct)).Select(r => r.Rule).FirstOrDefault(r => r.Code == code);
        if (rule is null)
        {
            return ServiceResult<AlertRuleResponse>.NotFound($"Alert rule '{code}' was not found.");
        }

        // A rule's shape is fixed by the code: only rules that use a margin / lookahead may get one.
        var errors = new Dictionary<string, string[]>();
        if (HasMargin(rule) != request.Margin.HasValue)
        {
            errors[nameof(UpdateAlertRuleRequest.Margin)] =
                [HasMargin(rule) ? "This rule needs a margin." : "This rule has no margin."];
        }
        if (HasLookahead(rule) != request.LookaheadHours.HasValue)
        {
            errors[nameof(UpdateAlertRuleRequest.LookaheadHours)] =
                [HasLookahead(rule) ? "This forecast rule needs a lookahead." : "Only forecast rules have a lookahead."];
        }
        if (errors.Count > 0)
        {
            return ServiceResult<AlertRuleResponse>.Invalid(errors);
        }

        rule.Severity = request.Severity;
        rule.Margin = request.Margin;
        rule.LookaheadHours = request.LookaheadHours;
        rule.IsActive = request.IsActive;
        rule.UpdatedAtUtc = _clock.GetUtcNow().UtcDateTime;
        rule.UpdatedByUserId = actor.UserId;
        await _rules.UpdateAsync(rule, ct);

        var saved = (await _rules.GetAllAsync(ct)).First(r => r.Rule.Code == code);
        return ServiceResult<AlertRuleResponse>.Success(ToResponse(saved.Rule, saved.UpdatedByName));
    }

    private static bool HasMargin(AlertRule r) => r.Code is AlertRules.HeatNear or AlertRules.ColdNear;

    private static bool HasLookahead(AlertRule r) => r.Source == RuleSource.Forecast;

    private static AlertRuleResponse ToResponse(AlertRule r, string? updatedBy) => new(r.Code, r.Name, r.Description,
        r.Family, r.Source, r.Severity, r.Margin, r.LookaheadHours, HasMargin(r), HasLookahead(r), r.IsActive,
        r.UpdatedAtUtc, updatedBy);
}
