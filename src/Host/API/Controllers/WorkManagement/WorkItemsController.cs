using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkManagement.Application.Commands;
using WorkManagement.Application.DTOs;
using WorkManagement.Application.Queries;

namespace API.Controllers;

/// <summary>
/// WorkItem (task) management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("WorkManagement")]
[API.Filters.Resource("work-items")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class WorkItemsController : ControllerBase
{
    private readonly ISender _mediator;

    public WorkItemsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of work items
    /// </summary>
    [HttpGet]
    [PermissionRequired("work-items.view")]
    [ProducesResponseType(typeof(PagedResult<WorkItemListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWorkItems(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? ownerEntityTypeKey = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetWorkItemsQuery(
            page,
            pageSize,
            search,
            ownerEntityTypeKey,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get work item by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("work-items.view")]
    [ProducesResponseType(typeof(WorkItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWorkItem(string id, CancellationToken ct = default)
    {
        var query = new GetWorkItemByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new work item
    /// </summary>
    [HttpPost]
    [PermissionRequired("work-items.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateWorkItem(
        [FromBody] CreateWorkItemRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateWorkItemCommand(
            request.Title,
            request.Description,
            request.Status,
            request.Priority,
            request.DueAt,
            request.OwnerEntityTypeKey,
            request.OwnerEntityId,
            request.AssignedToId
        );

        var result = await _mediator.Send(command, ct);

        return this.ToIdempotentCreatedResult(
            result,
            result.IsSuccess ? $"/api/v1/work-items/{result.Value}" : string.Empty,
            result.IsSuccess ? new { id = result.Value } : null
        );
    }

    /// <summary>
    /// Update a work item
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("work-items.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateWorkItem(
        string id,
        [FromBody] UpdateWorkItemRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateWorkItemCommand(
            id,
            request.Title,
            request.Description,
            request.Status,
            request.Priority,
            request.DueAt,
            request.AssignedToId,
            request.IsActive ?? true
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a work item (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("work-items.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteWorkItem(string id, CancellationToken ct = default)
    {
        var command = new DeleteWorkItemCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
