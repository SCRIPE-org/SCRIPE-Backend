using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Venue.Application.Queries;

namespace API.Controllers;

/// <summary>Read-only, source-truth Venue operational attention projection.</summary>
[ApiController, ApiVersion("1.0"), Route("api/v{version:apiVersion}/venue-attention")]
[BelongsToModule("Venue")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class VenueAttentionController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("venue-attention.view")]
    public async Task<IActionResult> Get(
        int page = 1,
        int pageSize = 20,
        string? kind = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetVenueAttentionSignalsQuery(page, Math.Min(pageSize, 100), kind),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
