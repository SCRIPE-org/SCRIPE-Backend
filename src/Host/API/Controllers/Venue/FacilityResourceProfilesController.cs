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
/// FacilityResourceProfile management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("facility-resource-profiles")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class FacilityResourceProfilesController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="FacilityResourceProfilesController"/>.</summary>
    public FacilityResourceProfilesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of facilityResourceProfiles
    /// </summary>
    [HttpGet]
    [PermissionRequired("facility-resource-profiles.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? facilityId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetFacilityResourceProfilesQuery(
            page,
            pageSize,
            search,
            facilityId,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get facilityResourceProfile by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("facility-resource-profiles.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetFacilityResourceProfileByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new facilityResourceProfile
    /// </summary>
    [HttpPost]
    [PermissionRequired("facility-resource-profiles.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateFacilityResourceProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateFacilityResourceProfileCommand(
            request.FacilityId,
            request.Code,
            request.Name,
            request.Description,
            request.ResourceKindCode,
            request.TimeZoneId,
            request.Days,
            request.OpensAt,
            request.ClosesAt,
            request.SetupBufferMinutes,
            request.CleanupBufferMinutes,
            request.UsageTypes ?? Array.Empty<UsageTypeInput>()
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
    /// Update an existing facilityResourceProfile
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("facility-resource-profiles.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateFacilityResourceProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateFacilityResourceProfileCommand(
            id,
            request.Code,
            request.Name,
            request.Description,
            request.ResourceKindCode,
            request.TimeZoneId,
            request.Days,
            request.OpensAt,
            request.ClosesAt,
            request.SetupBufferMinutes,
            request.CleanupBufferMinutes,
            request.UsageTypes ?? Array.Empty<UsageTypeInput>()
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete a facilityResourceProfile (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("facility-resource-profiles.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteFacilityResourceProfileCommand(id);
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }
}
