using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Features.CreateFeature;
using Entitlements.Application.Commands.Features.DeleteFeature;
using Entitlements.Application.Commands.Features.UpdateFeature;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetFeatureById;
using Entitlements.Application.Queries.Features.GetFeatures;
using Entitlements.Application.Queries.Features.GetGroupedFeatures;
using Entitlements.Application.Queries.Features.GetTenantEffectiveFeatures;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Feature management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("features")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class FeaturesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IFeatureChecker _featureChecker;

    public FeaturesController(ISender mediator, IFeatureChecker featureChecker)
    {
        _mediator = mediator;
        _featureChecker = featureChecker;
    }

    /// <summary>Get paginated list of features.</summary>
    [HttpGet]
    [PermissionRequired("features.view")]
    [ProducesResponseType(typeof(PagedResult<FeatureListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeatures(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetFeaturesQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get effective features for a tenant (resolved edition values + overrides).</summary>
    [HttpGet("effective")]
    [PermissionRequired("features.view")]
    [ProducesResponseType(typeof(List<TenantEffectiveFeatureResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetEffectiveFeatures(
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = new GetTenantEffectiveFeaturesQuery(tenantId);
        var result = await _mediator.Send(query, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>Get feature by ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("features.view")]
    [ProducesResponseType(typeof(FeatureResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFeature(string id, CancellationToken ct = default)
    {
        var query = new GetFeatureByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new feature.</summary>
    [HttpPost]
    [PermissionRequired("features.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateFeature(
        [FromBody] CreateFeatureRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateFeatureCommand(
            request.Name,
            request.ValueType,
            request.DefaultValue,
            request.Module,
            request.Description,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Category,
            request.SortOrder,
            request.IsMarketingOnly,
            request.IsVisibleInUI
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Created($"/api/v1/features/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update a feature.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("features.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateFeature(
        string id,
        [FromBody] UpdateFeatureRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateFeatureCommand(
            id,
            request.Name,
            request.ValueType,
            request.DefaultValue,
            request.Module,
            request.Description,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Category,
            request.SortOrder,
            request.IsMarketingOnly,
            request.IsVisibleInUI
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>Delete a feature (soft delete).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("features.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteFeature(string id, CancellationToken ct = default)
    {
        var command = new DeleteFeatureCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get ALL features grouped by Module → Category.
    /// Backend-driven hierarchy — no client-side grouping needed.
    /// Used by the Feature Catalog page and Edition Detail features tab.
    /// </summary>
    [HttpGet("grouped")]
    [PermissionRequired("features.view")]
    [ProducesResponseType(typeof(List<FeatureModuleGroup>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGroupedFeatures(
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        var query = new GetGroupedFeaturesQuery(search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Internal Cross-Module Endpoints (Microservices) ──────

    [HttpGet("internal/check-enabled")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> CheckEnabled(
        [FromQuery] Guid tenantId,
        [FromQuery] string featureName,
        CancellationToken ct
    )
    {
        var enabled = await _featureChecker.IsEnabledAsync(tenantId, featureName, ct);
        return Ok(enabled);
    }

    [HttpGet("internal/limit")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetLimit(
        [FromQuery] Guid tenantId,
        [FromQuery] string featureName,
        CancellationToken ct
    )
    {
        // A previously cached grant can outlive a downgrade on a separate host.
        if (featureName == ITenantCredentialLimitSource.FeatureName)
        {
            if (_featureChecker is not ILocalTenantCredentialLimitSource owner)
                return StatusCode(StatusCodes.Status503ServiceUnavailable);

            var current = await owner.GetCredentialLimitAsync(tenantId, ct);
            return current is int value
                ? Ok(value)
                : StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var limit = await _featureChecker.GetLimitAsync(tenantId, featureName, ct);
        return Ok(limit);
    }

    /// <summary>
    /// Internal provenance-preserving credential-limit endpoint for split-host callers.
    /// Distinguishes explicit <c>-1</c> unlimited grants from finite limits and fail-closed outages.
    /// </summary>
    [HttpGet("internal/tenant/{tenantId:guid}/credential-limit")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ProducesResponseType(typeof(TenantCredentialLimitResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(TenantCredentialLimitResponse),
        StatusCodes.Status503ServiceUnavailable
    )]
    public async Task<IActionResult> GetCredentialLimit(Guid tenantId, CancellationToken ct)
    {
        if (
            tenantId == Guid.Empty
            || _featureChecker is not ILocalTenantCredentialLimitSource owner
        )
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                TenantCredentialLimitResponse.FromResolved(null)
            );
        }

        var current = await owner.GetCredentialLimitAsync(tenantId, ct);
        var payload = TenantCredentialLimitResponse.FromResolved(current);
        return payload.Status == TenantCredentialLimitResponse.UnavailableStatus
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, payload)
            : Ok(payload);
    }

    [HttpGet("internal/tier")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetTenantTier([FromQuery] Guid tenantId, CancellationToken ct)
    {
        var tier = await _featureChecker.GetTenantTierLevelAsync(tenantId, ct);
        return Ok(tier);
    }
}
