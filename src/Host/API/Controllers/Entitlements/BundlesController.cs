using Asp.Versioning;
using Core.Application.Authorization;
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
/// Permission bundle management endpoints — CRUD for named permission packages.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/bundles")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class BundlesController(IMediator mediator) : ControllerBase
{
    /// <summary>Get paginated list of bundles.</summary>
    [HttpGet]
    [PermissionRequired("bundles.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBundles(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        var query = new GetBundlesPagedQuery(page, pageSize, search);
        var result = await mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a single bundle by ID with all rules.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("bundles.view_details")]
    [ProducesResponseType(typeof(BundleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBundle(string id, CancellationToken ct = default)
    {
        var query = new GetBundleByIdQuery(id);
        var result = await mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a new permission bundle.</summary>
    [HttpPost]
    [PermissionRequired("bundles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateBundle(
        [FromBody] CreateBundleRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateBundleCommand(
            request.Name,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description,
            request.PermissionRules,
            request.FeatureRules
        );
        var result = await mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/v1/bundles/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update an existing bundle's rules and metadata.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("bundles.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateBundle(
        string id,
        [FromBody] UpdateBundleRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateBundleCommand(
            id,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description,
            request.PermissionRules,
            request.FeatureRules
        );
        var result = await mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.NotFound => NotFound(
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>Soft-delete a bundle.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("bundles.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteBundle(string id, CancellationToken ct = default)
    {
        var command = new DeleteBundleCommand(id);
        var result = await mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}
