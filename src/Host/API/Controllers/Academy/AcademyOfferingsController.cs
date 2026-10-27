using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/offerings")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyOfferingsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyOfferingsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-offerings.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramOfferingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOfferings(
        [FromQuery] Guid? branchId = null,
        [FromQuery] Guid? seasonId = null,
        [FromQuery] Guid? programId = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetProgramOfferingsQuery(branchId, seasonId, programId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-offerings.create")]
    [ProducesResponseType(typeof(ProgramOfferingDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateOffering([FromBody] CreateProgramOfferingRequest request, CancellationToken ct = default)
    {
        var command = new CreateProgramOfferingCommand(
            request.ProgramId,
            request.BranchId,
            request.SeasonId,
            request.ExternalLocationId,
            request.NameEn,
            request.NameAr,
            request.StartDate,
            request.EndDate,
            request.MaxCapacity,
            request.MinCapacity,
            request.CatalogPriceDefinitionId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record CreateProgramOfferingRequest(
    Guid ProgramId,
    Guid BranchId,
    Guid SeasonId,
    Guid? ExternalLocationId,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    int MaxCapacity,
    int MinCapacity = 1,
    Guid? CatalogPriceDefinitionId = null
);
