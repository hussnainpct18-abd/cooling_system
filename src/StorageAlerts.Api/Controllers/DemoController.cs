using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using StorageAlerts.Application.Demo;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Api.Controllers;

/// <summary>
/// The live-demo tool: insert a simulated weather reading and run the rule engine on it.
/// Every endpoint answers 404 unless Demo:Enabled is true (only in appsettings.Development.json),
/// so in Production the tool does not exist.
/// </summary>
[Route("api/demo")]
public class DemoController : ApiControllerBase
{
    private readonly IDemoWeatherService _demo;
    private readonly DemoOptions _options;

    public DemoController(IDemoWeatherService demo, IOptions<DemoOptions> options)
    {
        _demo = demo;
        _options = options.Value;
    }

    /// <summary>Is the demo tool on? The frontend calls this to decide whether to show the Simulate tab.</summary>
    /// <response code="200">The demo tool is enabled.</response>
    /// <response code="404">The demo tool is disabled.</response>
    [HttpGet("status")]
    [ProducesResponseType(typeof(DemoStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<DemoStatusResponse> Status() =>
        _options.Enabled ? Ok(new DemoStatusResponse(true)) : Disabled();

    /// <summary>Stores a simulated reading (source "simulation") and runs the rule engine. Administrator only.</summary>
    /// <remarks>
    /// Example body:
    ///
    ///     { "locationId": 1, "readingType": "Observation", "temperatureC": 41, "humidityPct": 40 }
    ///
    /// The reading gets its own fetch run (trigger "Simulated"), exactly like real data.
    /// </remarks>
    /// <response code="200">Stored; body = the evaluation it caused and the alerts it changed.</response>
    /// <response code="400">Values out of range.</response>
    /// <response code="403">Only an Administrator may simulate.</response>
    /// <response code="404">Demo tool disabled, or unknown location.</response>
    [HttpPost("weather-readings")]
    [Authorize(Roles = nameof(UserRole.Administrator))]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(SimulateWeatherResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SimulateWeatherResponse>> Simulate(SimulateWeatherRequest request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return Disabled();
        }

        var result = await _demo.SimulateAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result);
    }

    private ObjectResult Disabled() => Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found",
        detail: "The demo tool is disabled (Demo:Enabled = false).");
}
