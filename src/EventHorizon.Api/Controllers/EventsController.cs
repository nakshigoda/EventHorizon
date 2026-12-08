using EventHorizon.Application.Contracts.Common;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHorizon.Api.Controllers;

[ApiController]
[Route("api/events")]
[Authorize(Policy = "RequireReadAccess")]
public sealed class EventsController(IEventService eventService) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = "RequireAnalystAccess")]
    [ProducesResponseType<IngestEventResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IngestEventResponse>> Ingest(
        [FromBody] IngestEventRequest request,
        CancellationToken cancellationToken)
    {
        var response = await eventService.IngestAsync(request, cancellationToken);
        return AcceptedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<EventSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<EventSummaryDto>>> List(
        [FromQuery] ProcessingStatus? status,
        [FromQuery] EventSeverity? severity,
        [FromQuery] string? eventType,
        [FromQuery] string? source,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var result = await eventService.ListAsync(status, severity, eventType, source, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EventDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var item = await eventService.GetByIdAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost("{id:guid}/retry")]
    [Authorize(Policy = "RequireAnalystAccess")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Retry(Guid id, CancellationToken cancellationToken)
    {
        var found = await eventService.RequeueAsync(id, cancellationToken);
        return found ? Accepted() : NotFound();
    }
}
