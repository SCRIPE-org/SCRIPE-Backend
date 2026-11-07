using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SportsCore.Application.DTOs;
using SportsCore.Application.Queries;

namespace API.Controllers.SportsCore;

/// <summary>
/// Public taxonomy API for querying canonical sports and disciplines.
/// Accessible to authenticated tenant operators across all modules.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/sports")]
[Route("api/sports")]
[BelongsToModule("SportsCore")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class SportsController : ControllerBase
{
    private readonly ISender _mediator;

    public SportsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SportDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSports(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetSportsQuery(ActiveOnly: true), ct);
        if (result.IsFailure)
        {
            return BadRequest(result.Error);
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(SportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSportById(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetSportByIdQuery(id), ct);
        if (result.IsFailure)
        {
            return NotFound(result.Error);
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}/disciplines")]
    [ProducesResponseType(typeof(IReadOnlyList<DisciplineDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDisciplines(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetDisciplinesBySportQuery(id, ActiveOnly: true), ct);
        if (result.IsFailure)
        {
            return BadRequest(result.Error);
        }

        return Ok(result.Value);
    }
}
