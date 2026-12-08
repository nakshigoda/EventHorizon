using EventHorizon.Application.Contracts.System;
using EventHorizon.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHorizon.Api.Controllers;

[ApiController]
[Route("api/system")]
[Authorize(Policy = "RequireAdminAccess")]
public sealed class SystemController(ISystemConfigService systemConfigService) : ControllerBase
{
    [HttpGet("config")]
    [ProducesResponseType<SystemConfigDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemConfigDto>> GetConfig(CancellationToken cancellationToken)
    {
        return Ok(await systemConfigService.GetAsync(cancellationToken));
    }

    [HttpPut("config")]
    [ProducesResponseType<SystemConfigDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SystemConfigDto>> UpdateConfig(
        [FromBody] UpdateSystemConfigRequest request,
        CancellationToken cancellationToken)
    {
        var updatedBy = User.Identity?.Name ?? "admin";
        return Ok(await systemConfigService.UpdateAsync(request, updatedBy, cancellationToken));
    }
}
