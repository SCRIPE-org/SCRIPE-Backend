using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Application.Queries;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/availability")]
[BelongsToModule("ResourceSchedulingBooking")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class AvailabilityController : ControllerBase
{
    private readonly ISender _mediator;
    public AvailabilityController(ISender mediator) => _mediator = mediator;

    [HttpGet("search")]
    [PermissionRequired("availability-search.view")]
    [ProducesResponseType(typeof(AvailabilitySearchResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromQuery] string resourceId,
        [FromQuery] string timeZoneId,
        [FromQuery] DateTime startLocal,
        [FromQuery] DateTime endLocal,
        [FromQuery] int quantity = 1,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new SearchAvailabilityQuery(resourceId, timeZoneId, startLocal, endLocal, quantity), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
