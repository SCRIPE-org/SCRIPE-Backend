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

/// <summary>Explicit operational authoring API for RSB maintenance-block truth.</summary>
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("maintenance-blocks")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class MaintenanceBlocksController(ISender mediator) : ControllerBase
{
    /// <summary>Gets paginated maintenance blocks for a schedulable resource.</summary>
    [HttpGet]
    [PermissionRequired("maintenance-blocks.view")]
    public async Task<IActionResult> Get(
        string resourceId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await mediator.Send(
            new GetMaintenanceBlocksQuery(resourceId, page, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Gets a single maintenance block by encrypted identifier.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("maintenance-blocks.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetMaintenanceBlockByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Creates a new maintenance block interval for a schedulable resource.</summary>
    [HttpPost]
    [PermissionRequired("maintenance-blocks.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateResourceBlockRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new CreateMaintenanceBlockCommand(
                request.ResourceId,
                request.TimeZoneId,
                request.StartLocal,
                request.EndLocal,
                request.HardBlock,
                request.Reason
            ),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            result,
            $"/api/v1/maintenance-blocks/{result.Value}",
            new { id = result.Value }
        );
    }

    /// <summary>Updates an existing maintenance block interval with optimistic concurrency verification.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("maintenance-blocks.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateResourceBlockRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new UpdateMaintenanceBlockCommand(
                id,
                request.TimeZoneId,
                request.StartLocal,
                request.EndLocal,
                request.HardBlock,
                request.Reason,
                request.ExpectedVersion,
                request.RowVersion
            ),
            ct
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>Soft-deletes a maintenance block interval after validating expected version and concurrency token.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("maintenance-blocks.delete")]
    public async Task<IActionResult> Delete(
        string id,
        [FromQuery] long expectedVersion,
        [FromQuery] byte[]? rowVersion = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new DeleteMaintenanceBlockCommand(id, expectedVersion, rowVersion),
            ct
        );
        return this.ToIdempotentOkResult(result);
    }
}
