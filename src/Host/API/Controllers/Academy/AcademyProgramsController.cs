using Academy.Application.Commands;
using Academy.Application.Queries;
using Academy.Domain.Enums;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/programs")]
[BelongsToModule("Academy")]
[Resource("academy-programs")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyProgramsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyProgramsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramWireResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPrograms(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? sportId = null,
        [FromQuery] bool? isPublishedOnly = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetProgramsQuery(sportId, isPublishedOnly), ct);
        return result.IsSuccess
            ? Ok(result.Value.Select(p => AcademyWireMapping.MapProgram(_idEncryption, p)).ToList())
            : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(ProgramWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProgramById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetProgramByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapProgram(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-programs.create")]
    [ProducesResponseType(typeof(ProgramWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateProgram(
        [FromBody] CreateProgramRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.SportId,
                nameof(request.SportId),
                out var sportId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.DisciplineId,
                nameof(request.DisciplineId),
                out var disciplineId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new CreateProgramCommand(
            sportId,
            disciplineId,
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
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapProgram(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/publish")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(typeof(ProgramWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PublishProgram(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new PublishProgramCommand(id), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapProgram(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }
}

public sealed record CreateProgramRequest(
    string SportId,
    string? DisciplineId,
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
