using System.Security.Claims;
using EventHorizon.Application.Contracts.Alerts;
using EventHorizon.Application.Contracts.Common;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHorizon.Api.Controllers;

[ApiController]
[Route("api/alerts")]
[Authorize(Policy = "RequireReadAccess")]
public sealed class AlertsController(IAlertService alertService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<AlertSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AlertSummaryDto>>> List(
        [FromQuery] AlertStatus? status,
        [FromQuery] AlertSeverity? severity,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var result = await alertService.ListAsync(status, severity, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AlertDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AlertDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var alert = await alertService.GetByIdAsync(id, cancellationToken);
        return alert is null ? NotFound() : Ok(alert);
    }

    [HttpGet("{id:guid}/investigation")]
    [ProducesResponseType<AlertInvestigationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AlertInvestigationDto>> GetInvestigation(
        Guid id,
        CancellationToken cancellationToken)
    {
        var investigation = await alertService.GetInvestigationAsync(id, cancellationToken);
        return investigation is null ? NotFound() : Ok(investigation);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "RequireAnalystAccess")]
    [ProducesResponseType<AlertDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AlertDetailDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateAlertStatusRequest request,
        CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name ?? "analyst";
        var updated = await alertService.UpdateStatusAsync(id, request, actor, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpPost("{id:guid}/notes")]
    [Authorize(Policy = "RequireAnalystAccess")]
    [ProducesResponseType<AlertInvestigationNoteDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AlertInvestigationNoteDto>> AddNote(
        Guid id,
        [FromBody] AddInvestigationNoteRequest request,
        CancellationToken cancellationToken)
    {
        var authorIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Guid? authorId = Guid.TryParse(authorIdClaim, out var parsed) ? parsed : null;
        var authorName = User.Identity?.Name ?? "analyst";

        var created = await alertService.AddNoteAsync(id, request, authorId, authorName, cancellationToken);
        return created is null
            ? NotFound()
            : Created($"/api/alerts/{id}/investigation", created);
    }
}
