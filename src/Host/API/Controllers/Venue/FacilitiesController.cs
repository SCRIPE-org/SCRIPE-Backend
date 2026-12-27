using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;

namespace API.Controllers;

/// <summary>
/// Facility management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("facilities")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class FacilitiesController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="FacilitiesController"/>.</summary>
    public FacilitiesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of facilities
    /// </summary>
    [HttpGet]
    [PermissionRequired("facilities.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetFacilitiesQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get facility by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("facilities.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetFacilityByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new facility
    /// </summary>
    [HttpPost]
    [PermissionRequired("facilities.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateFacilityRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateFacilityCommand(
            request.VenueProfileId,
            request.Code,
            request.Name,
            request.Description
        );
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetById),
            id => new { id },
            id => new { id }
        );
    }

    /// <summary>
    /// Update an existing facility
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("facilities.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateFacilityRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateFacilityCommand(id, request.Code, request.Name, request.Description)
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete a facility (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("facilities.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteFacilityCommand(id);
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }
}
