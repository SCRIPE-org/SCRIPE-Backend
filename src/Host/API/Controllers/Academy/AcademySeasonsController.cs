using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/seasons")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademySeasonsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademySeasonsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<SeasonDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSeasons(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetSeasonsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-programs.create")]
    [ProducesResponseType(typeof(SeasonDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateSeason([FromBody] CreateSeasonRequest request, CancellationToken ct = default)
    {
        var command = new CreateSeasonCommand(request.NameEn, request.NameAr, request.StartDate, request.EndDate);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("{id:guid}")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(typeof(SeasonDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateSeason(
        [FromRoute] Guid id,
        [FromBody] UpdateSeasonRequest request,
        CancellationToken ct = default)
    {
        if (!Enum.TryParse<SeasonStatus>(request.Status, true, out var status))
        {
            return BadRequest(new { code = "INVALID_STATUS", message = $"Invalid season status: {request.Status}" });
        }

        var command = new UpdateSeasonCommand(id, request.NameEn, request.NameAr, request.StartDate, request.EndDate, status);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record CreateSeasonRequest(
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate
);

public sealed record UpdateSeasonRequest(
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status
);
