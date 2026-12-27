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
[Route("api/v{version:apiVersion}/academy/locations")]
[BelongsToModule("Academy")]
[Resource("academy-locations")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyLocationsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyLocationsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet]
    [PermissionRequired("academy-locations.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<ExternalLocationWireResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetLocations(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetExternalLocationsQuery(branchId), ct);
        return result.IsSuccess
            ? Ok(
                result.Value.Select(l => AcademyWireMapping.MapLocation(_idEncryption, l)).ToList()
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-locations.create")]
    [ProducesResponseType(typeof(ExternalLocationWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateLocation(
        [FromBody] CreateExternalLocationRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.BranchId,
                nameof(request.BranchId),
                out var branchId,
                out var err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new CreateExternalLocationCommand(
            branchId,
            request.NameEn,
            request.NameAr,
            request.Address,
            request.ContactName,
            request.ContactPhone,
            request.Notes
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapLocation(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }
}

public sealed record CreateExternalLocationRequest(
    string? BranchId,
    string NameEn,
    string NameAr,
    string? Address,
    string? ContactName,
    string? ContactPhone,
    string? Notes
);
