using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Edition management endpoints — manage subscription plans with feature bundles.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class EditionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public EditionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get paginated list of editions.</summary>
    [HttpGet]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(PagedResult<EditionListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEditions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool includeRetired = false,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetEditionsQuery(page, pageSize, search, includeRetired);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get edition by ID with all feature values.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(EditionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEdition(string id, CancellationToken ct = default)
    {
        var query = new GetEditionByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a new edition with optional initial feature values.</summary>
    [HttpPost]
    [PermissionRequired("editions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateEdition(
        [FromBody] CreateEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateEditionCommand(
            request.Name,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description,
            request.Features
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/v1/editions/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update an edition's metadata.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateEdition(
        string id,
        [FromBody] UpdateEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateEditionCommand(
            id,
            request.Name,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>Set a feature value on an edition.</summary>
    [HttpPut("{editionId}/features/{featureId}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetEditionFeature(
        string editionId,
        string featureId,
        [FromBody] SetEditionFeatureValueRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SetEditionFeatureCommand(editionId, featureId, request.Value);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Attach a bundle to an edition.</summary>
    [HttpPost("{editionId}/bundles")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AttachBundle(
        string editionId,
        [FromBody] AttachBundleRequest request,
        CancellationToken ct = default
    )
    {
        var command = new AttachBundleToEditionCommand(editionId, request.BundleId);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>Detach a bundle from an edition.</summary>
    [HttpDelete("{editionId}/bundles/{bundleId}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DetachBundle(
        string editionId,
        string bundleId,
        CancellationToken ct = default
    )
    {
        var command = new DetachBundleFromEditionCommand(editionId, bundleId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Delete an edition (soft delete).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("editions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteEdition(string id, CancellationToken ct = default)
    {
        var command = new DeleteEditionCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}

/// <summary>Request body for setting a feature value.</summary>
public sealed record SetEditionFeatureValueRequest(string Value);

/// <summary>Request body for attaching a bundle.</summary>
public sealed record AttachBundleRequest(string BundleId);
