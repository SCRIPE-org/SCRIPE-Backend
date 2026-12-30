using Academy.Application.Commands;
using Academy.Application.Queries;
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
[Route("api/v{version:apiVersion}/academy/offerings")]
[BelongsToModule("Academy")]
[Resource("academy-offerings")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyOfferingsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyOfferingsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet]
    [PermissionRequired("academy-offerings.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<ProgramOfferingWireResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetOfferings(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? seasonId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? programId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetProgramOfferingsQuery(branchId, seasonId, programId),
            ct
        );
        return result.IsSuccess
            ? Ok(
                result.Value.Select(o => AcademyWireMapping.MapOffering(_idEncryption, o)).ToList()
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-offerings.create")]
    [ProducesResponseType(typeof(ProgramOfferingWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateOffering(
        [FromBody] CreateProgramOfferingRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.ProgramId,
                nameof(request.ProgramId),
                out var programId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.BranchId,
                nameof(request.BranchId),
                out var branchId,
                out err
            )
            || !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.SeasonId,
                nameof(request.SeasonId),
                out var seasonId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.ExternalLocationId,
                nameof(request.ExternalLocationId),
                out var externalLocationId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.CatalogPriceDefinitionId,
                nameof(request.CatalogPriceDefinitionId),
                out var catalogPriceDefinitionId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new CreateProgramOfferingCommand(
            programId,
            branchId,
            seasonId,
            externalLocationId,
            request.NameEn,
            request.NameAr,
            request.StartDate,
            request.EndDate,
            request.MaxCapacity,
            request.MinCapacity,
            catalogPriceDefinitionId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapOffering(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }
}

public sealed record CreateProgramOfferingRequest(
    string ProgramId,
    string BranchId,
    string SeasonId,
    string? ExternalLocationId,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    int MaxCapacity,
    int MinCapacity = 1,
    string? CatalogPriceDefinitionId = null
);
