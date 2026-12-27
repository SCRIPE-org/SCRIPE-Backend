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
/// SchedulableResource management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("schedulable-resources")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class SchedulableResourcesController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="SchedulableResourcesController"/>.</summary>
    public SchedulableResourcesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of schedulableResources
    /// </summary>
    [HttpGet]
    [PermissionRequired("schedulable-resources.view")]
    [ProducesResponseType(
        typeof(PagedResult<SchedulableResourceListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetSchedulableResources(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string[]? facilityResourceProfileIds = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var profileIds = facilityResourceProfileIds
            ?.SelectMany(value =>
                value.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            .ToArray();
        var query = new GetSchedulableResourcesQuery(
            page,
            pageSize,
            search,
            profileIds,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get schedulableResource by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("schedulable-resources.view")]
    [ProducesResponseType(typeof(SchedulableResourceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSchedulableResource(
        string id,
        CancellationToken ct = default
    )
    {
        var query = new GetSchedulableResourceByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new schedulableResource
    /// </summary>
    [HttpPost]
    [PermissionRequired("schedulable-resources.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateSchedulableResource(
        [FromBody] CreateSchedulableResourceRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateSchedulableResourceCommand(
            request.FacilityResourceProfileId,
            request.Name,
            request.Description,
            request.ParentSchedulableResourceId,
            request.IsComposite,
            request.NamedUnitLabel,
            request.UnitCount,
            request.AllocationMode,
            request.MaxConcurrentUsage,
            request.SlotPolicy,
            request.ImageUrl,
            request.PhotoMetadata
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            result,
            $"/api/v1/schedulable-resources/{result.Value}",
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update a schedulableResource
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("schedulable-resources.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateSchedulableResource(
        string id,
        [FromBody] UpdateSchedulableResourceRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateSchedulableResourceCommand(
            id,
            request.Name,
            request.Description,
            request.ParentSchedulableResourceId,
            request.IsComposite,
            request.NamedUnitLabel,
            request.UnitCount,
            request.AllocationMode,
            request.MaxConcurrentUsage,
            request.SlotPolicy,
            request.ImageUrl,
            request.PhotoMetadata
        )
        {
            RowVersion = request.RowVersion,
        };

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete a schedulableResource (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("schedulable-resources.delete")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSchedulableResource(
        string id,
        CancellationToken ct = default
    )
    {
        var command = new DeleteSchedulableResourceCommand(id);
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>Get the full publication checklist for a schedulable resource.</summary>
    [HttpGet("{id}/publication-checklist")]
    [PermissionRequired("schedulable-resources.view")]
    [ProducesResponseType(typeof(PublicationChecklistReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublicationChecklist(
        string id,
        CancellationToken ct = default
    )
    {
        var query = new GetSchedulableResourcePublicationChecklistQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Publish a schedulable resource for operational scheduling.</summary>
    [HttpPost("{id}/publish")]
    [PermissionRequired("schedulable-resources.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PublishSchedulableResource(
        string id,
        CancellationToken ct = default
    )
    {
        var command = new PublishSchedulableResourceCommand(id);
        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentOkResult(result);
    }
}
