using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorageAlerts.Application.Common;
using StorageAlerts.Application.Weather;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// Weather data: stored readings, latest weather per location (with freshness), fetch-run
/// history, and a manual "fetch now" trigger. Read-only except for the trigger.
/// Any logged-in user may read; only an Administrator may trigger a run.
/// </summary>
[Route("api/weather")]
public class WeatherController : ApiControllerBase
{
    private readonly IWeatherQueryService _queryService;
    private readonly IWeatherIngestionService _ingestionService;

    public WeatherController(IWeatherQueryService queryService, IWeatherIngestionService ingestionService)
    {
        _queryService = queryService;
        _ingestionService = ingestionService;
    }

    /// <summary>Searches stored weather readings (paged, newest valid time first).</summary>
    /// <remarks>
    /// All filters are optional. Times are UTC, e.g. <c>?locationId=1&amp;type=Forecast&amp;fromUtc=2026-12-15T00:00:00Z</c>.
    /// </remarks>
    /// <response code="200">One page of readings.</response>
    /// <response code="400">pageSize outside 1-200, page &lt; 1, fromUtc after toUtc, or an unknown type.</response>
    [HttpGet("readings")]
    [ProducesResponseType(typeof(PagedResult<WeatherReadingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<WeatherReadingResponse>>> GetReadings(
        [FromQuery] WeatherReadingQuery query, CancellationToken cancellationToken)
    {
        var result = await _queryService.SearchReadingsAsync(query, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Latest observation + current forecast for one location, with a freshness verdict.</summary>
    /// <remarks>
    /// The forecast hours come from the most recent successful fetch. <c>isStale</c> is true when the
    /// last successful fetch is older than Weather:StaleAfterMinutes (or never happened): such data
    /// must be treated as UNKNOWN, not as safe. <c>validAtLocal</c> is for display only.
    /// </remarks>
    /// <param name="id">Location id.</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">Latest weather and freshness.</response>
    /// <response code="404">No active location has this id.</response>
    [HttpGet("/api/locations/{id:int}/weather/latest")]
    [ProducesResponseType(typeof(LatestWeatherResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LatestWeatherResponse>> GetLatest(int id, CancellationToken cancellationToken)
    {
        var result = await _queryService.GetLatestAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Fetch-run history, newest first.</summary>
    /// <response code="200">One page of runs.</response>
    /// <response code="400">Invalid page or pageSize.</response>
    [HttpGet("fetch-runs")]
    [ProducesResponseType(typeof(PagedResult<WeatherFetchRunSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<WeatherFetchRunSummary>>> GetFetchRuns(
        [FromQuery] PagedQuery query, CancellationToken cancellationToken)
    {
        var result = await _queryService.GetFetchRunsAsync(query, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>One fetch run with the result for every location.</summary>
    /// <param name="id">Run id.</param>
    /// <param name="cancellationToken">Cancelled if the client disconnects.</param>
    /// <response code="200">The run and its per-location attempts.</response>
    /// <response code="404">No run has this id.</response>
    [HttpGet("fetch-runs/{id:long}")]
    [ProducesResponseType(typeof(WeatherFetchRunDetails), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WeatherFetchRunDetails>> GetFetchRun(long id, CancellationToken cancellationToken)
    {
        var result = await _queryService.GetFetchRunAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    /// <summary>Starts a Manual weather fetch for all active locations now.</summary>
    /// <remarks>
    /// The run is executed during the request (a few seconds) and its summary is returned.
    /// The Location header points to the run's details. Only one run can execute at a time
    /// (database lock shared with the Worker), so a second trigger gets 409.
    /// </remarks>
    /// <response code="202">The run was executed; body = run summary (check "status").</response>
    /// <response code="403">Only an Administrator may trigger a run.</response>
    /// <response code="409">Another run is already in progress (recorded as a Skipped run).</response>
    [HttpPost("fetch-runs")]
    [Authorize(Roles = nameof(UserRole.Administrator))]
    [ProducesResponseType(typeof(WeatherFetchRunSummary), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WeatherFetchRunSummary>> TriggerFetchRun()
    {
        // CancellationToken.None on purpose: once started, a run should finish and be recorded,
        // even if the caller closes the browser tab.
        var summary = await _ingestionService.RunAsync(FetchTriggerType.Manual, CancellationToken.None);

        if (summary.Status == FetchRunStatus.Skipped)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflict",
                detail: $"A weather run is already in progress. This request was recorded as skipped run {summary.RunId}.");
        }

        return AcceptedAtAction(nameof(GetFetchRun), new { id = summary.RunId }, summary);
    }
}
