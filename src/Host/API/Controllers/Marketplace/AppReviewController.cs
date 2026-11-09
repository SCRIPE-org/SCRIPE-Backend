using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Marketplace;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/reviews")]
[Authorize]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class AppReviewController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    [HttpGet]
    [PermissionRequired("appreviews.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByListing(
        [FromQuery] string appListingId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        var decryptedAppListingId = idEncryption.TryDecrypt(appListingId);
        if (decryptedAppListingId is null || decryptedAppListingId == Guid.Empty)
            return this.BadRequestError("Invalid app listing ID.");
        var result = await mediator.Send(
            new GetAppReviewsQuery(decryptedAppListingId.Value, page, Math.Min(pageSize, 100)),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("appreviews.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateAppReviewRequest request,
        CancellationToken ct
    )
    {
        var decryptedAppListingId = idEncryption.TryDecrypt(request.AppListingId);
        var decryptedTenantId = idEncryption.TryDecrypt(request.TenantId);
        var decryptedUserId = idEncryption.TryDecrypt(request.UserId);
        if (
            decryptedAppListingId is null
            || decryptedAppListingId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
            || decryptedUserId is null
            || decryptedUserId == Guid.Empty
        )
            return this.BadRequestError("Invalid app listing, tenant, or user ID.");

        var command = new CreateAppReviewCommand(
            decryptedAppListingId.Value,
            decryptedTenantId.Value,
            decryptedUserId.Value,
            request.Rating,
            request.Title,
            request.Content
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/marketplace/reviews/{encryptedId}", new { id = encryptedId });
    }

    [HttpDelete("{id}")]
    [PermissionRequired("appreviews.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid review ID.");
        var result = await mediator.Send(new DeleteAppReviewCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }
}
