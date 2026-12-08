using EventHorizon.Application.Contracts.Scenarios;
using EventHorizon.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHorizon.Api.Controllers;

[ApiController]
[Route("api/scenarios")]
public sealed class ScenariosController(IScenarioService scenarioService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "RequireReadAccess")]
    [ProducesResponseType<IReadOnlyList<ScenarioDefinitionDto>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ScenarioDefinitionDto>> List()
    {
        return Ok(scenarioService.GetScenarios());
    }

    [HttpPost("{key}/run")]
    [Authorize(Policy = "RequireAnalystAccess")]
    [ProducesResponseType<ScenarioRunResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ScenarioRunResponse>> Run(
        string key,
        [FromBody] RunScenarioRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await scenarioService.RunScenarioAsync(key, request, cancellationToken);
        return result is null ? NotFound() : Accepted(result);
    }

    [HttpGet("runs/{correlationId}")]
    [Authorize(Policy = "RequireReadAccess")]
    [ProducesResponseType<ScenarioRunStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ScenarioRunStatusDto>> GetRunStatus(
        string correlationId,
        CancellationToken cancellationToken)
    {
        var status = await scenarioService.GetRunStatusAsync(correlationId, cancellationToken);
        return status is null ? NotFound() : Ok(status);
    }
}
