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
[Route("api/v{version:apiVersion}/academy/programs")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyProgramsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyProgramsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPrograms(
        [FromQuery] Guid? sportId = null,
        [FromQuery] bool? isPublishedOnly = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetProgramsQuery(sportId, isPublishedOnly), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProgramById(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetProgramByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-programs.create")]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateProgram([FromBody] CreateProgramRequest request, CancellationToken ct = default)
    {
        var command = new CreateProgramCommand(
            request.SportId,
            request.DisciplineId,
            request.Code,
            request.NameEn,
            request.NameAr,
            request.DescriptionEn,
            request.DescriptionAr,
            request.MinAge,
            request.MaxAge,
            request.Level,
            request.GenderCriteria
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/publish")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(typeof(ProgramDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PublishProgram(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new PublishProgramCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record CreateProgramRequest(
    Guid SportId,
    Guid? DisciplineId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int MinAge,
    int MaxAge,
    ProgramLevel Level,
    GenderCriteria GenderCriteria
);
