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
/// VenueProfile management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("venue-profiles")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class VenueProfilesController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="VenueProfilesController"/>.</summary>
    public VenueProfilesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of venueProfiles
    /// </summary>
    [HttpGet]
    [PermissionRequired("venue-profiles.view")]
    [ProducesResponseType(typeof(PagedResult<VenueProfileListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetVenueProfiles(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetVenueProfilesQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get venueProfile by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("venue-profiles.view")]
    [ProducesResponseType(typeof(VenueProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVenueProfile(string id, CancellationToken ct = default)
    {
        var query = new GetVenueProfileByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new venueProfile
    /// </summary>
    [HttpPost]
    [PermissionRequired("venue-profiles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateVenueProfile(
        [FromBody] CreateVenueProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateVenueProfileCommand(
            request.SiteId,
            request.Code,
            request.Name,
            request.Description,
            request.EnableGuestExperience,
            request.ExposeCancellationToGuests
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            result,
            $"/api/v1/venue-profiles/{result.Value}",
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update a venueProfile
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("venue-profiles.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateVenueProfile(
        string id,
        [FromBody] UpdateVenueProfileRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateVenueProfileCommand(
            id,
            request.Code,
            request.Name,
            request.Description,
            request.IsActive ?? true,
            request.EnableGuestExperience,
            request.ExposeCancellationToGuests
        )
        {
            RowVersion = request.RowVersion,
        };

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete a venueProfile (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("venue-profiles.delete")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteVenueProfile(string id, CancellationToken ct = default)
    {
        var command = new DeleteVenueProfileCommand(id);
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }
}
