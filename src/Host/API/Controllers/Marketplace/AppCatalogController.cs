using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;
using Marketplace.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Marketplace;

/// <summary>
/// Marketplace App Catalog — Browse, search, and manage app listings.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/catalog")]
[Authorize]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class AppCatalogController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    /// <summary>Browse published app listings with optional search, category, pricing, and sort filters</summary>
    [HttpGet]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? categoryId = null,
        [FromQuery] bool? publishedOnly = null,
        [FromQuery] PricingModel? pricingModel = null,
        [FromQuery] string? sortBy = null,
        CancellationToken ct = default
    )
    {
        Guid? decryptedCategoryId = null;
        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            decryptedCategoryId = idEncryption.TryDecrypt(categoryId);
            if (decryptedCategoryId is null || decryptedCategoryId == Guid.Empty)
                return this.BadRequestError("Invalid category ID.");
        }

        var result = await mediator.Send(
            new GetAppListingsQuery(
                page,
                Math.Min(pageSize, 100),
                search,
                decryptedCategoryId,
                publishedOnly,
                pricingModel,
                sortBy
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get featured listings for the storefront hero section</summary>
    [HttpGet("featured")]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeatured(
        [FromQuery] int limit = 10,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetFeaturedListingsQuery(Math.Min(limit, 50)), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get full details of a specific app listing</summary>
    [HttpGet("{id}")]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.NotFoundError("Invalid app listing ID.");
        var result = await mediator.Send(new GetAppListingByIdQuery(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return Ok(result.Value);
    }

    /// <summary>Create a new app listing (developer submits app to marketplace)</summary>
    [HttpPost]
    [PermissionRequired("applistings.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateAppListingRequest request,
        CancellationToken ct
    )
    {
        var decryptedPluginId = idEncryption.TryDecrypt(request.PluginId);
        var decryptedDeveloperProfileId = idEncryption.TryDecrypt(request.DeveloperProfileId);
        if (
            decryptedPluginId is null
            || decryptedPluginId == Guid.Empty
            || decryptedDeveloperProfileId is null
            || decryptedDeveloperProfileId == Guid.Empty
        )
            return this.BadRequestError("Invalid plugin or developer profile ID.");

        List<Guid>? decryptedCategoryIds = null;
        if (request.CategoryIds != null)
        {
            decryptedCategoryIds = new List<Guid>();
            foreach (var catId in request.CategoryIds)
            {
                var decryptedCatId = idEncryption.TryDecrypt(catId);
                if (decryptedCatId is null || decryptedCatId == Guid.Empty)
                    return this.BadRequestError("Invalid category ID.");
                decryptedCategoryIds.Add(decryptedCatId.Value);
            }
        }

        var command = new CreateAppListingCommand(
            decryptedPluginId.Value,
            decryptedDeveloperProfileId.Value,
            request.Name,
            request.Tagline,
            request.Description,
            request.IconUrl,
            request.Version,
            decryptedCategoryIds
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Created($"api/v1/marketplace/catalog/{encryptedId}", new { id = encryptedId });
    }

    /// <summary>Update an existing app listing's metadata</summary>
    [HttpPut("{id}")]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateAppListingRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid app listing ID.");
        var command = new UpdateAppListingCommand(
            decryptedId.Value,
            request.Name,
            request.Tagline,
            request.Description,
            request.IconUrl,
            request.Version
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Publish an app listing (make it visible in the storefront)</summary>
    [HttpPost("{id}/publish")]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Publish(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid app listing ID.");
        var result = await mediator.Send(new PublishAppListingCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Unpublish an app listing (hide from storefront)</summary>
    [HttpPost("{id}/unpublish")]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unpublish(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid app listing ID.");
        var result = await mediator.Send(new UnpublishAppListingCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Toggle featured status for an app listing</summary>
    [HttpPost("{id}/feature")]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Feature(
        string id,
        [FromQuery] bool isFeatured,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid app listing ID.");
        var result = await mediator.Send(
            new FeatureAppListingCommand(decryptedId.Value, isFeatured),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Soft-delete an app listing</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("applistings.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return this.BadRequestError("Invalid app listing ID.");
        var result = await mediator.Send(new DeleteAppListingCommand(decryptedId.Value), ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        return NoContent();
    }

    /// <summary>Set or update pricing for an app listing</summary>
    [HttpPut("{id}/pricing")]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetPricing(
        string id,
        [FromBody] SetAppPricingRequest request,
        CancellationToken ct
    )
    {
        var decryptedId = idEncryption.TryDecrypt(id);
        var decryptedAppListingId = idEncryption.TryDecrypt(request.AppListingId);
        if (
            decryptedId is null
            || decryptedId == Guid.Empty
            || decryptedAppListingId is null
            || decryptedAppListingId == Guid.Empty
        )
            return this.BadRequestError("Invalid app listing ID.");

        if (decryptedId != decryptedAppListingId)
            return this.BadRequestError("Route ID does not match body AppListingId.");

        var command = new SetAppPricingCommand(
            decryptedAppListingId.Value,
            request.Model,
            request.Price,
            request.Currency,
            request.TrialDays
        );

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);
        var encryptedId = idEncryption.Encrypt(result.Value);
        return Ok(new { id = encryptedId });
    }
}
