using EventHorizon.Application.Contracts.Rules;
using EventHorizon.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventHorizon.Api.Controllers;

[ApiController]
[Route("api/rules")]
[Authorize(Policy = "RequireReadAccess")]
public sealed class RulesController(IRuleService ruleService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DetectionRuleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DetectionRuleDto>>> List(CancellationToken cancellationToken)
    {
        var rules = await ruleService.ListAsync(cancellationToken);
        return Ok(rules);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<DetectionRuleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DetectionRuleDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var rule = await ruleService.GetByIdAsync(id, cancellationToken);
        return rule is null ? NotFound() : Ok(rule);
    }

    [HttpPost]
    [Authorize(Policy = "RequireAdminAccess")]
    [ProducesResponseType<DetectionRuleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DetectionRuleDto>> Create(
        [FromBody] CreateDetectionRuleRequest request,
        CancellationToken cancellationToken)
    {
        var created = await ruleService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = "RequireAdminAccess")]
    [ProducesResponseType<DetectionRuleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DetectionRuleDto>> Update(
        Guid id,
        [FromBody] UpdateDetectionRuleRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await ruleService.UpdateAsync(id, request, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }
}
