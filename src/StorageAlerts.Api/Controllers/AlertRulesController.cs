using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// The rule engine's settings (severity, margin, look-ahead, on/off). Administrator only. A change applies
/// to FUTURE evaluations only: past alerts keep the values in their snapshot.
/// </summary>
[Route("api/alert-rules")]
[Authorize(Roles = nameof(UserRole.Administrator))]
public class AlertRulesController : ApiControllerBase
{
    private readonly IAlertRuleService _rules;

    public AlertRulesController(IAlertRuleService rules)
    {
        _rules = rules;
    }

    /// <summary>All rules in display order.</summary>
    /// <response code="200">The rules.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AlertRuleResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AlertRuleResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await _rules.GetAllAsync(cancellationToken));

    /// <summary>Changes one rule's settings.</summary>
    /// <response code="200">The updated rule.</response>
    /// <response code="400">Validation failed (e.g. a margin on a rule that has none).</response>
    /// <response code="404">No rule has this code.</response>
    [HttpPut("{code}")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AlertRuleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AlertRuleResponse>> Update(string code, UpdateAlertRuleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _rules.UpdateAsync(code, request, CurrentActor, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }
}
