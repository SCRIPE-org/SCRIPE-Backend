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
            // Customization system (retired Studio JSON fields AllowedLayoutsJson, SlotConfigJson,
            // and DraftDashboardThemeJson are intentionally dropped as null no-ops so existing
            // columns stay intact without accepting new writes; DashboardThemeJson stays live
            // while tenant display prefs remain backed by it).
            request.LoginBrandingJson,
            request.DashboardThemeJson,
            AllowedLayoutsJson: null,
            request.AllowAdminThemeOverride,
            request.AllowedAdminSettingsJson,
            request.DraftBrandingJson,
            request.LoginTextOverridesJson,
            request.CustomFeaturesJson,
            SlotConfigJson: null,
            request.TermsOfServiceUrl,
            request.PrivacyPolicyUrl,
            VenueOperatorScopeMode: request.ResolveOperationalScopeMode(),
            PasswordRequireLowercase: request.PasswordRequireLowercase,
            PasswordHistoryCount: request.PasswordHistoryCount,
            CheckBreachedPasswords: request.CheckBreachedPasswords,
            AuthenticationMode: request.AuthenticationMode,
            AllowOwnerBreakGlassLocalLogin: request.AllowOwnerBreakGlassLocalLogin,
            DraftDashboardThemeJson: null,
            DefaultThemeMode: request.DefaultThemeMode,
            DefaultLanguage: request.DefaultLanguage,
            DefaultSidebarCollapsed: request.DefaultSidebarCollapsed,
            AllowUserPreferenceOverride: request.AllowUserPreferenceOverride,
            AllowedUserPreferencePathsJson: request.AllowedUserPreferencePathsJson
        )
        {
            RowVersion = request.RowVersion,
            StepUpToken = request.StepUpToken,
        };

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates security policies (password, lockout, MFA, SSO/IdP mode, operational scope)
    /// for a specific tenant. Strictly requires <c>tenant_security_policy.update</c>,
    /// Sudo step-up elevation, and a matching <c>RowVersion</c> concurrency token.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="request">The tenant security policy update payload.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>No content when updated; 403 on unauthorized/missing sudo; 409 on RowVersion conflict.</returns>
    [HttpPut("{id}/security-policy")]
    [PermissionRequired("tenant_security_policy.update")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateTenantSecurityPolicy(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateTenantSecurityPolicyRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateTenantSecurityPolicyCommand(
            TenantId: id,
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
