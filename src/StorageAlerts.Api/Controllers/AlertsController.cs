using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Alerts;
using StorageAlerts.Application.Common;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// Alerts raised by the rule engine: list (with polling), detail (audit view), summary, acknowledge,
/// resolve, and the rule-engine run history. Any logged-in user may read and acknowledge;
/// only a Regional manager or Administrator may resolve; only an Administrator may start an evaluation.
/// </summary>
[Route("api/alerts")]
public class AlertsController : ApiControllerBase
{
    private const string ManagerOrAdmin = nameof(UserRole.RegionalManager) + "," + nameof(UserRole.Administrator);

    private readonly IAlertService _alerts;
    private readonly IAlertEvaluationService _evaluation;

    public AlertsController(IAlertService alerts, IAlertEvaluationService evaluation)
    {
        _alerts = alerts;
        _evaluation = evaluation;
    }

    /// <summary>Searches alerts (paged). Also used for polling with changedSinceUtc.</summary>
    /// <remarks>
    /// Example: <c>?state=Open&amp;state=Acknowledged&amp;severity=Critical&amp;locationId=1&amp;sort=SeverityDesc</c>.
    ///
    /// Polling: send <c>changedSinceUtc</c> = the <c>serverTimeUtc</c> of the previous response. Only alerts
    /// changed after that time come back (any state, so a client also sees resolutions).
    /// </remarks>
    /// <response code="200">One page of alerts plus serverTimeUtc.</response>
    /// <response code="400">Invalid paging, raisedFromUtc after raisedToUtc, unknown enum value or search too long.</response>
    [HttpGet]
    [ProducesResponseType(typeof(AlertListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AlertListResponse>> Search([FromQuery] AlertQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _alerts.SearchAsync(query, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Counts for the KPI chips and the dock badge.</summary>
    /// <response code="200">Counts of unresolved alerts.</response>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(AlertSummaryResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AlertSummaryResponse>> Summary(CancellationToken cancellationToken) =>
        Ok(await _alerts.GetSummaryAsync(cancellationToken));

    /// <summary>One alert with its snapshot ("why it fired"), readings and timeline.</summary>
    /// <param name="id">Alert id.</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">The alert.</response>
    /// <response code="404">No alert has this id.</response>
    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(AlertDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AlertDetailResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        var result = await _alerts.GetDetailAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>"I have seen it and I am on it." Any logged-in role. Allowed while Open or Acknowledged.</summary>
    /// <param name="id">Alert id.</param>
    /// <param name="request">Optional note (max 500) and the version you saw.</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">Acknowledged; body = the updated alert.</response>
    /// <response code="400">Note too long.</response>
    /// <response code="404">No alert has this id.</response>
    /// <response code="409">Already resolved, or changed since the version you sent.</response>
    [HttpPost("{id:long}/acknowledge")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AlertDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AlertDetailResponse>> Acknowledge(long id, AcknowledgeAlertRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _alerts.AcknowledgeAsync(id, CurrentUserId, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Closes the alert with a required note. Regional manager or Administrator only.</summary>
    /// <param name="id">Alert id.</param>
    /// <param name="request">Required note (1-500) and the version you saw.</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">Resolved; body = the updated alert.</response>
    /// <response code="400">Note missing or too long.</response>
    /// <response code="403">Room operators may not resolve.</response>
    /// <response code="404">No alert has this id.</response>
    /// <response code="409">Already resolved, or changed since the version you sent.</response>
    [HttpPost("{id:long}/resolve")]
    [Authorize(Roles = ManagerOrAdmin)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AlertDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AlertDetailResponse>> Resolve(long id, ResolveAlertRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _alerts.ResolveAsync(id, CurrentUserId, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Rule-engine run history, newest first.</summary>
    /// <remarks>Add <c>?fetchRunId=12</c> to find the evaluation a weather fetch run started.</remarks>
    /// <response code="200">One page of runs.</response>
    /// <response code="400">Invalid paging.</response>
    [HttpGet("evaluations")]
    [ProducesResponseType(typeof(PagedResult<EvaluationRunResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<EvaluationRunResponse>>> GetEvaluations(
        [FromQuery] EvaluationRunQuery query, CancellationToken cancellationToken)
    {
        var result = await _alerts.GetEvaluationRunsAsync(query, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Runs the rule engine now over the stored weather. Administrator only.</summary>
    /// <remarks>Runs during the request (fast: no provider calls) and returns the run with its counters.</remarks>
    /// <response code="202">The evaluation ran; body = the run and the alerts it changed.</response>
    /// <response code="403">Only an Administrator may start an evaluation.</response>
    /// <response code="409">Another evaluation is in progress (recorded as a Skipped run).</response>
    [HttpPost("evaluations")]
    [Authorize(Roles = nameof(UserRole.Administrator))]
    [ProducesResponseType(typeof(EvaluationResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EvaluationResult>> RunEvaluation()
    {
        // CancellationToken.None: once started, the run should finish and be recorded.
        var result = await _evaluation.EvaluateAsync(EvaluationTrigger.Manual, null, CancellationToken.None);
        if (result.Run.Status == EvaluationRunStatus.Skipped)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflict",
                detail: $"An evaluation is already in progress. This request was recorded as skipped run {result.Run.Id}.");
        }

        return StatusCode(StatusCodes.Status202Accepted, result);
    }
}
