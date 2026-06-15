
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Abstractions;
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
public class AppReviewController(
    ISender mediator,
    IIdEncryptionService idEncryption
) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("appreviews.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByListing(
        [FromQuery] string appListingId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var decryptedAppListingId = idEncryption.Decrypt(appListingId);
        var result = await mediator.Send(
            new GetAppReviewsQuery(decryptedAppListingId, page, Math.Min(pageSize, 100)), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    [HttpPost]
    [PermissionRequired("appreviews.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateAppReviewRequest request, CancellationToken ct)
    {
        var decryptedAppListingId = idEncryption.Decrypt(request.AppListingId);
        var decryptedTenantId = idEncryption.Decrypt(request.TenantId);
        var decryptedUserId = idEncryption.Decrypt(request.UserId);

        var command = new CreateAppReviewCommand(
            decryptedAppListingId, decryptedTenantId,
            decryptedUserId, request.Rating,
            request.Title, request.Content);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/marketplace/reviews/{encryptedId}", new { id = encryptedId });
    }

    [HttpDelete("{id}")]
    [PermissionRequired("appreviews.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.Decrypt(id);
        var result = await mediator.Send(new DeleteAppReviewCommand(decryptedId), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
