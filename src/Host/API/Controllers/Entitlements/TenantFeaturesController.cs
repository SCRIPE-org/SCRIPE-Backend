using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;
using Entitlements.Application.Commands.Overrides.SetFeatureOverride;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetResolvedFeatures;
using Entitlements.Application.Queries.Overrides.GetTenantOverrides;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant feature management endpoints — view resolved features, manage per-tenant overrides.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tenants/{tenantId}/features")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("features")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class TenantFeaturesController : ControllerBase
{
    private readonly ISender _mediator;

    public TenantFeaturesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get all feature overrides for a tenant.</summary>
    [HttpGet("overrides")]
    [PermissionRequired("features.view")]
    [ProducesResponseType(typeof(List<FeatureOverrideResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOverrides(string tenantId, CancellationToken ct = default)
    {
        var query = new GetTenantOverridesQuery(tenantId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get all resolved (effective) features for a tenant.</summary>
    [HttpGet("resolved")]
    [PermissionRequired("features.view")]
    [ProducesResponseType(typeof(List<ResolvedFeatureDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetResolvedFeatures(
        string tenantId,
        CancellationToken ct = default
    )
    {
        var query = new GetResolvedFeaturesQuery(tenantId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Set (add or update) a feature override for a tenant.</summary>
    [HttpPut("{featureId}")]
    [PermissionRequired("features.override")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetOverride(
        string tenantId,
        string featureId,
        [FromBody] SetOverrideRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SetFeatureOverrideCommand(
            tenantId,
            featureId,
            request.Value,
            request.Reason
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Ok(new { id = result.Value });
    }

    /// <summary>Remove a feature override for a tenant.</summary>
    [HttpDelete("{featureId}")]
    [PermissionRequired("features.override")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveOverride(
        string tenantId,
        string featureId,
        CancellationToken ct = default
    )
    {
        var command = new RemoveFeatureOverrideCommand(tenantId, featureId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
