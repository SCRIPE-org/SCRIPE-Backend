using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="TenantsController"/> covering tenant configuration and branding settings.
/// </summary>
public sealed partial class TenantsController
{
    /// <summary>
    /// Gets settings for a specific tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <returns>The configuration and branding settings for the tenant.</returns>
    [HttpGet("{id}/settings")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(TenantSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantSettings(string id)
    {
        var query = new GetTenantSettingsQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates settings for a specific tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="request">The tenant settings update payload.</param>
    /// <returns>No content when settings are updated.</returns>
    [HttpPut("{id}/settings")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTenantSettings(
        string id,
        [FromBody] UpdateTenantSettingsRequest request
    )
    {
        var command = new UpdateTenantSettingsCommand(
            id,
            request.MaxAdmins,
            request.MaxRoles,
            request.MaxSubTenants,
            request.PasswordMinLength,
            request.PasswordRequireUppercase,
            request.PasswordRequireNumber,
            request.PasswordRequireSpecial,
            request.PasswordExpiryDays,
            request.LoginLockoutThreshold,
            request.LoginLockoutMinutes,
            request.Require2FA,
            request.AuditRetentionDays,
            request.AuditEnabled,
            request.LogoUrl,
            request.PrimaryColor,
            request.CompanyName,
            request.SecondaryColor,
            request.FaviconUrl,
            request.LoginHeadline,
            request.LoginSubtitle,
            request.IdentityProviderMode,
            // Customization system
            request.LoginBrandingJson,
            request.DashboardThemeJson,
            request.AllowedLayoutsJson,
            request.AllowAdminThemeOverride,
            request.AllowedAdminSettingsJson,
            request.DraftBrandingJson,
            request.LoginTextOverridesJson,
            request.CustomFeaturesJson,
            request.SlotConfigJson,
            request.TermsOfServiceUrl,
            request.PrivacyPolicyUrl,
            VenueOperatorScopeMode: request.ResolveOperationalScopeMode(),
            PasswordRequireLowercase: request.PasswordRequireLowercase,
            PasswordHistoryCount: request.PasswordHistoryCount,
            CheckBreachedPasswords: request.CheckBreachedPasswords,
            AuthenticationMode: request.AuthenticationMode,
            AllowOwnerBreakGlassLocalLogin: request.AllowOwnerBreakGlassLocalLogin
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
