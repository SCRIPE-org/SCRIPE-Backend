using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Queries;

namespace API.Controllers;

/// <summary>
/// Branch management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("OrganizationCore")]
[API.Filters.Resource("branches")]
[Authorize]
[EnableRateLimiting("per-user")]
public class BranchesController : ControllerBase
{
    private readonly ISender _mediator;

    public BranchesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of branches
    /// </summary>
    [HttpGet]
    [PermissionRequired("branches.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetBranchesQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Backfill one bounded batch of versioned branch search keys. Repeat until the result is zero.
    /// Restricted in the handler to platform operators; this is an explicit maintenance action.
    /// </summary>
    [HttpPost("search-index/backfill")]
    [OperationalUserOnly]
    public async Task<IActionResult> BackfillSearchIndex(
        [FromQuery] int batchSize = 200,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new BackfillBranchSearchNamesCommand(batchSize), ct);
        return result.IsSuccess
            ? Ok(new { updated = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get branch by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("branches.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetBranchByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new branch
    /// </summary>
    [HttpPost]
    [PermissionRequired("branches.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateBranchRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateBranchCommand(
            request.Name,
            request.BusinessUnitId,
            request.TimeZone
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an existing branch
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("branches.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateBranchRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateBranchCommand(
            id,
            request.Name,
            request.BusinessUnitId,
            request.TimeZone
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a branch (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("branches.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteBranchCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
