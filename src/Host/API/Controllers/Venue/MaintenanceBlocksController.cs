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
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class MaintenanceBlocksController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("maintenance-blocks.view")]
    public async Task<IActionResult> Get(
        string resourceId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetMaintenanceBlocksQuery(resourceId, page, Math.Min(pageSize, 100)),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("maintenance-blocks.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetMaintenanceBlockByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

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
        return result.IsSuccess
            ? Created($"/api/v1/maintenance-blocks/{result.Value}", new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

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
                request.ExpectedVersion
            ),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("maintenance-blocks.delete")]
    public async Task<IActionResult> Delete(
        string id,
        [FromQuery] long expectedVersion,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new DeleteMaintenanceBlockCommand(id, expectedVersion),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
