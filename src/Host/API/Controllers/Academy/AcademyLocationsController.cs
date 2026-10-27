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
[Route("api/v{version:apiVersion}/academy/locations")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyLocationsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyLocationsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-locations.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ExternalLocationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLocations([FromQuery] Guid? branchId = null, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetExternalLocationsQuery(branchId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-locations.create")]
    [ProducesResponseType(typeof(ExternalLocationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateLocation([FromBody] CreateExternalLocationRequest request, CancellationToken ct = default)
    {
        var command = new CreateExternalLocationCommand(
            request.BranchId,
            request.NameEn,
            request.NameAr,
            request.Address,
            request.ContactName,
            request.ContactPhone,
            request.Notes
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record CreateExternalLocationRequest(
    Guid? BranchId,
    string NameEn,
    string NameAr,
    string? Address,
    string? ContactName,
    string? ContactPhone,
    string? Notes
);
