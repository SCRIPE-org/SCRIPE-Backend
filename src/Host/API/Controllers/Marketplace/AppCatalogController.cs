using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;

namespace API.Controllers.Marketplace;

/// <summary>
/// Marketplace App Catalog — Browse, search, and manage app listings.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/catalog")]
[Authorize]
[BelongsToModule("Marketplace")]
public class AppCatalogController(ISender mediator) : ControllerBase
{
    /// <summary>Browse published app listings with optional search and category filters</summary>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] bool? publishedOnly = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new GetAppListingsQuery(page, Math.Min(pageSize, 100), search, categoryId, publishedOnly), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get featured listings for the storefront hero section</summary>
    [HttpGet("featured")]
    [AdminOnly]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeatured([FromQuery] int limit = 10, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetFeaturedListingsQuery(Math.Min(limit, 50)), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get full details of a specific app listing</summary>
    [HttpGet("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetAppListingByIdQuery(id), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>Create a new app listing (developer submits app to marketplace)</summary>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("applistings.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateAppListingRequest request, CancellationToken ct)
    {
        var command = new CreateAppListingCommand(
            request.PluginId, request.DeveloperProfileId, request.Name,
            request.Tagline, request.Description, request.IconUrl,
            request.Version, request.CategoryIds);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/marketplace/catalog/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update an existing app listing's metadata</summary>
    [HttpPut("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAppListingRequest request, CancellationToken ct)
    {
        var command = new UpdateAppListingCommand(
            id, request.Name, request.Tagline,
            request.Description, request.IconUrl, request.Version);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Publish an app listing (make it visible in the storefront)</summary>
    [HttpPost("{id:guid}/publish")]
    [AdminOnly]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new PublishAppListingCommand(id), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Unpublish an app listing (hide from storefront)</summary>
    [HttpPost("{id:guid}/unpublish")]
    [AdminOnly]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Unpublish(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new UnpublishAppListingCommand(id), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Toggle featured status for an app listing</summary>
    [HttpPost("{id:guid}/feature")]
    [AdminOnly]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Feature(Guid id, [FromQuery] bool isFeatured, CancellationToken ct)
    {
        var result = await mediator.Send(new FeatureAppListingCommand(id, isFeatured), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Soft-delete an app listing</summary>
    [HttpDelete("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("applistings.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new DeleteAppListingCommand(id), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Set or update pricing for an app listing</summary>
    [HttpPut("{id:guid}/pricing")]
    [AdminOnly]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetPricing(Guid id, [FromBody] SetAppPricingRequest request, CancellationToken ct)
    {
        if (id != request.AppListingId)
            return BadRequest(new { error = "Route ID does not match body AppListingId." });

        var command = new SetAppPricingCommand(
            request.AppListingId, request.Model,
            request.Price, request.Currency, request.TrialDays);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Ok(new { id = result.Value });
    }
}
