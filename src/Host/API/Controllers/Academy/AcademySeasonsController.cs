using Academy.Application.Commands;
using Academy.Application.Queries;
using Academy.Domain.Enums;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/seasons")]
[BelongsToModule("Academy")]
[Resource("academy-programs")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademySeasonsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademySeasonsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet]
    [PermissionRequired("academy-programs.view")]
    [ProducesResponseType(typeof(IReadOnlyList<SeasonWireResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSeasons(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetSeasonsQuery(), ct);
        return result.IsSuccess
            ? Ok(result.Value.Select(s => AcademyWireMapping.MapSeason(_idEncryption, s)).ToList())
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-programs.create")]
    [ProducesResponseType(typeof(SeasonWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateSeason(
        [FromBody] CreateSeasonRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateSeasonCommand(
            request.NameEn,
            request.NameAr,
            request.StartDate,
            request.EndDate
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapSeason(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("academy-programs.update")]
    [ProducesResponseType(typeof(SeasonWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateSeason(
        [FromRoute, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateSeasonRequest request,
        CancellationToken ct = default
    )
    {
        if (!Enum.TryParse<SeasonStatus>(request.Status, true, out var status))
        {
            return this.ErrorResult(
                Error.Validation("INVALID_STATUS", $"Invalid season status: {request.Status}")
            );
        }

        var command = new UpdateSeasonCommand(
            id,
            request.NameEn,
            request.NameAr,
            request.StartDate,
            request.EndDate,
            status,
            request.ExpectedVersion
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapSeason(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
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
    string Status,
    string? ExpectedVersion = null
);
