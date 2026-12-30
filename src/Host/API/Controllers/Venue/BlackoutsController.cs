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

/// <summary>Explicit operational authoring API for RSB blackout truth.</summary>
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("blackouts")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class BlackoutsController(ISender mediator) : ControllerBase
{
    /// <summary>Gets paginated blackouts for a schedulable resource.</summary>
    [HttpGet]
    [PermissionRequired("blackouts.view")]
    public async Task<IActionResult> Get(
        string resourceId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await mediator.Send(new GetBlackoutsQuery(resourceId, page, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Gets a single blackout by encrypted identifier.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("blackouts.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetBlackoutByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Creates a new blackout interval for a schedulable resource.</summary>
    [HttpPost]
    [PermissionRequired("blackouts.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateResourceBlockRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new CreateBlackoutCommand(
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
            $"/api/v1/blackouts/{result.Value}",
            new { id = result.Value }
        );
    }

    /// <summary>Updates an existing blackout interval with optimistic concurrency verification.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("blackouts.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateResourceBlockRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new UpdateBlackoutCommand(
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

    /// <summary>Soft-deletes a blackout interval after validating expected version and concurrency token.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("blackouts.delete")]
    public async Task<IActionResult> Delete(
        string id,
        [FromQuery] long expectedVersion,
        [FromQuery] byte[]? rowVersion = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new DeleteBlackoutCommand(id, expectedVersion, rowVersion),
            ct
        );
        return this.ToIdempotentOkResult(result);
    }
}
