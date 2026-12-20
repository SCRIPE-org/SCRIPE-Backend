using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Governed <c>/overview</c> layout (<c>CUST-063</c>) and Venue operational scope mode (<c>CUST-081</c>)
/// endpoints on <see cref="TenantSettingsController"/>.
/// </summary>
public sealed partial class TenantSettingsController
{
    /// <summary>
    /// Retrieves the governed Tenant Command Center (<c>/overview</c>) widget layout for the active tenant.
    /// Executes zero database writes.
    /// </summary>
    [HttpGet("overview-layout")]
    [PermissionRequired("tenant_settings.view")]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(TenantOverviewLayoutDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOverviewLayout(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetCurrentTenantOverviewLayoutQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates the governed Tenant Command Center (<c>/overview</c>) widget layout for the active tenant.
    /// Requires <c>tenant_settings.update</c>, non-impersonated session, valid semantic widget IDs
    /// (<c>WGT-DEC-02</c>), and a matching <c>RowVersion</c>.
    /// </summary>
    [HttpPut("overview-layout")]
    [PermissionRequired("tenant_settings.update")]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(TenantOverviewLayoutDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateOverviewLayout(
        [FromBody] UpdateTenantOverviewLayoutRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateCurrentTenantOverviewLayoutCommand(request, request.RowVersion);
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Retrieves the authoritative <c>VenueOperatorScopeMode</c> policy for the active tenant.
    /// Executes zero database writes.
    /// </summary>
    [HttpGet("venue-scope-mode")]
    [PermissionRequired("tenant_settings.view")]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(TenantVenueScopeModeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVenueScopeMode(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetCurrentTenantVenueScopeModeQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates the authoritative <c>VenueOperatorScopeMode</c> policy for the active tenant.
    /// Strictly requires <c>tenant_security_policy.update</c>, Sudo elevation, non-impersonated session,
    /// and a matching <c>RowVersion</c> (<c>VETO-825-01</c> / <c>VETO-825-06</c>).
    /// </summary>
    [HttpPut("venue-scope-mode")]
    [PermissionRequired("tenant_security_policy.update")]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(TenantVenueScopeModeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateVenueScopeMode(
        [FromBody] UpdateTenantVenueScopeModeRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateCurrentTenantVenueScopeModeCommand(
            VenueOperatorScopeMode: request.ResolveOperationalScopeMode(),
            RowVersion: request.RowVersion,
            StepUpToken: request.StepUpToken
        );
        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result);
    }
}
