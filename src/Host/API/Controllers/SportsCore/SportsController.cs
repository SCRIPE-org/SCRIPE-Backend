using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions.Sports;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SportsCore.Application.Queries;

namespace API.Controllers.SportsCore;

/// <summary>
/// Public taxonomy API for querying canonical sports and disciplines.
/// Accessible to authenticated tenant operators across all modules with SportsCore.Enabled.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/sports")]
[BelongsToModule("SportsCore")]
[Resource("sports-core.sports")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class SportsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ISecureIdCodec _idCodec;

    public SportsController(ISender mediator, ISecureIdCodec idCodec)
    {
        _mediator = mediator;
        _idCodec = idCodec;
    }

    /// <summary>
    /// Lists active canonical sports with encrypted wire identifiers.
    /// </summary>
    [HttpGet]
    [PermissionRequired("sports-core.sports.view")]
    [ProducesResponseType(typeof(IReadOnlyList<SportResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSports(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetSportsQuery(ActiveOnly: true), ct);
        if (result.IsFailure)
        {
            return this.ErrorResult(result.Error);
        }

        IReadOnlyList<SportResponse> response = result.Value.Select(MapSport).ToList();
        return Ok(response);
    }

    /// <summary>
    /// Retrieves a canonical sport by its encrypted identifier.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("sports-core.sports.view")]
    [ProducesResponseType(typeof(SportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSportById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct
    )
    {
        if (id == Guid.Empty)
        {
            return this.ErrorResult(Error.Validation("ENTITY_INVALID_ID", "Invalid sport ID."));
        }

        var result = await _mediator.Send(new GetSportByIdQuery(id), ct);
        if (result.IsFailure)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(MapSport(result.Value));
    }

    /// <summary>
    /// Lists active disciplines for a canonical sport by its encrypted identifier.
    /// </summary>
    [HttpGet("{id}/disciplines")]
    [PermissionRequired("sports-core.sports.view")]
    [ProducesResponseType(typeof(IReadOnlyList<DisciplineResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetDisciplines(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct
    )
    {
        if (id == Guid.Empty)
        {
            return this.ErrorResult(Error.Validation("ENTITY_INVALID_ID", "Invalid sport ID."));
        }

        var result = await _mediator.Send(new GetDisciplinesBySportQuery(id, ActiveOnly: true), ct);
        if (result.IsFailure)
        {
            return this.ErrorResult(result.Error);
        }

        IReadOnlyList<DisciplineResponse> response = result.Value.Select(MapDiscipline).ToList();
        return Ok(response);
    }

    private SportResponse MapSport(SportDto dto) =>
        new(
            _idCodec.Encrypt(dto.Id),
            dto.Code,
            dto.NameEn,
            dto.NameAr,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.IsActive
        );

    private DisciplineResponse MapDiscipline(DisciplineDto dto) =>
        new(
            _idCodec.Encrypt(dto.Id),
            _idCodec.Encrypt(dto.SportId),
            dto.Code,
            dto.NameEn,
            dto.NameAr,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.IsActive
        );
}

/// <summary>
/// Wire-safe sport taxonomy response with encrypted identifier.
/// </summary>
public sealed record SportResponse(
    string Id,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsActive
);

/// <summary>
/// Wire-safe sport discipline response with encrypted identifiers.
/// </summary>
public sealed record DisciplineResponse(
    string Id,
    string SportId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsActive
);
