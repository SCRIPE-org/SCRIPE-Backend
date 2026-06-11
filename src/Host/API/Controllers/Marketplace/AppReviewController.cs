
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;

namespace API.Controllers.Marketplace;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/reviews")]
[Authorize]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class AppReviewController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("appreviews.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByListing(
        [FromQuery] Guid appListingId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new GetAppReviewsQuery(appListingId, page, Math.Min(pageSize, 100)), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    [HttpPost]
    [PermissionRequired("appreviews.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateAppReviewRequest request, CancellationToken ct)
    {
        var command = new CreateAppReviewCommand(
            request.AppListingId, request.TenantId,
            request.UserId, request.Rating,
            request.Title, request.Content);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/marketplace/reviews/{result.Value}", new { id = result.Value });
    }

    [HttpDelete("{id:guid}")]
    [PermissionRequired("appreviews.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new DeleteAppReviewCommand(id), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
