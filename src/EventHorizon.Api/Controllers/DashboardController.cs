using EventHorizon.Application.Contracts.Dashboard;
using EventHorizon.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHorizon.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    [HttpGet("overview")]
    [Authorize(Policy = "RequireReadAccess")]
    [ProducesResponseType<DashboardOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardOverviewDto>> GetOverview(CancellationToken cancellationToken)
    {
        return Ok(await dashboardService.GetOverviewAsync(cancellationToken));
    }

    [HttpGet("processing-health")]
    [Authorize(Policy = "RequireReadAccess")]
    [ProducesResponseType<ProcessingHealthDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProcessingHealthDto>> GetProcessingHealth(CancellationToken cancellationToken)
    {
        return Ok(await dashboardService.GetProcessingHealthAsync(cancellationToken));
    }

    [HttpGet("activity")]
    [Authorize(Policy = "RequireReadAccess")]
    [ProducesResponseType<DashboardActivityDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardActivityDto>> GetActivity(CancellationToken cancellationToken)
    {
        return Ok(await dashboardService.GetActivityAsync(cancellationToken));
    }

    [HttpGet("status")]
    [AllowAnonymous]
    [ProducesResponseType<SystemStatusDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemStatusDto>> GetSystemStatus(CancellationToken cancellationToken)
    {
        return Ok(await dashboardService.GetSystemStatusAsync(cancellationToken));
    }
}
