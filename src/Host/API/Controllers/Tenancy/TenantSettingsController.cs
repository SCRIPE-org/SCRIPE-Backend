using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Dedicated controller for tenant authentication, password, MFA, lockout, and operational
/// security policy configuration. Separated from general branding/customization settings under
/// SCRIPE-805 (F-SEC-001) so branding operators cannot silently weaken tenant security.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tenant-settings")]
[Authorize]
[OperationalUserOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("tenant_security_policy")]
[Produces("application/json")]
[EnableRateLimiting("mutation-api")]
public sealed partial class TenantSettingsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantSettingsController"/>.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    public TenantSettingsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Updates the security policy settings (password complexity, lockout thresholds, 2FA enforcement,
    /// IdP mode, authentication mode, and operational scope mode) for the current caller's tenant.
    /// Requires <c>tenant_security_policy.update</c>, Sudo elevation, and a valid <c>RowVersion</c>.
    /// </summary>
    /// <param name="request">The security policy update request payload.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>No content when updated; 403 on missing permission/sudo; 409 on RowVersion conflict.</returns>
    [HttpPut("security-policy")]
    [PermissionRequired("tenant_security_policy.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateSecurityPolicy(
        [FromBody] UpdateTenantSecurityPolicyRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateCurrentTenantSecurityPolicyCommand(
            PasswordMinLength: request.PasswordMinLength,
            PasswordRequireUppercase: request.PasswordRequireUppercase,
            PasswordRequireNumber: request.PasswordRequireNumber,
            PasswordRequireSpecial: request.PasswordRequireSpecial,
            PasswordRequireLowercase: request.PasswordRequireLowercase,
            PasswordHistoryCount: request.PasswordHistoryCount,
            PasswordExpiryDays: request.PasswordExpiryDays,
            CheckBreachedPasswords: request.CheckBreachedPasswords,
            LoginLockoutThreshold: request.LoginLockoutThreshold,
            LoginLockoutMinutes: request.LoginLockoutMinutes,
            Require2FA: request.Require2FA,
            IdentityProviderMode: request.IdentityProviderMode,
            AuthenticationMode: request.AuthenticationMode,
            AllowOwnerBreakGlassLocalLogin: request.AllowOwnerBreakGlassLocalLogin,
            VenueOperatorScopeMode: request.ResolveOperationalScopeMode(),
            RowVersion: request.RowVersion,
            StepUpToken: request.StepUpToken
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
