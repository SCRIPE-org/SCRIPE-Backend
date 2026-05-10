using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using global::Identity.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Customization endpoints: tenant branding, settings, themes, dashboard presets, and system-level defaults.
/// This controller handles all customization-related operations that are isolated from core Identity management.
/// In microservice mode (MODULE_NAME=Customization), only this controller and ThemesController are loaded.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/Tenants")]
[BelongsToModule("Customization")]
[AdminOnly]
public class CustomizationController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;

    public CustomizationController(
        ISender mediator,
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepository,
        IIdEncryptionService idEncryption,
        IConfiguration configuration
    )
    {
        _mediator = mediator;
        _tenantRepository = tenantRepository;
        _customizationRepository = customizationRepository;
        _idEncryption = idEncryption;
        _configuration = configuration;
    }

    // ═══════════════════════════════════════════════════════════════
    //  PRE-AUTH DOMAIN RESOLUTION (Anonymous)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Resolve a tenant by domain or code for pre-authentication branding.
    /// Supports: ?domain=acme.nexora.com (production) or ?code=ACME (dev fallback).
    /// PUBLIC — no authentication required.
    /// </summary>
    [HttpGet("resolve")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PublicTenantBrandingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResolveTenantByDomain(
        [FromQuery] string? domain = null,
        [FromQuery] string? code = null,
        [FromQuery] string? page = null
    )
    {
        if (string.IsNullOrWhiteSpace(domain) && string.IsNullOrWhiteSpace(code))
        {
            return BadRequest(
                new { error = "Either 'domain' or 'code' query parameter is required" }
            );
        }

        var query = new ResolveTenantByDomainQuery(domain, code, page);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    //  TENANT BRANDING (Post-Login)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get MY tenant branding (current user's tenant).
    /// Used post-login by the frontend TenantBrandingProvider to show
    /// tenant logo, name, and colors across all dashboard layouts.
    /// System admins receive system-level branding defaults with mode:"system".
    /// </summary>
    [HttpGet("my/branding")]
    [ProducesResponseType(typeof(PublicTenantBrandingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTenantBranding()
    {
        var tenantIdClaim = User.FindFirst("tenantId")?.Value;
        if (string.IsNullOrEmpty(tenantIdClaim) || !Guid.TryParse(tenantIdClaim, out var tenantId))
        {
            // System admin — return system branding defaults
            var sysSettings = await _customizationRepository.GetSystemSettingsAsync();
            return Ok(
                new PublicTenantBrandingDto(
                    TenantId: null,
                    Name: _configuration["Branding:PlatformName"] ?? "NEXORA",
                    CompanyName: sysSettings?.DefaultCompanyName,
                    LogoUrl: sysSettings?.DefaultLogoUrl,
                    FaviconUrl: sysSettings?.DefaultFaviconUrl,
                    PrimaryColor: sysSettings?.DefaultPrimaryColor,
                    SecondaryColor: sysSettings?.DefaultSecondaryColor,
                    LoginHeadline: sysSettings?.DefaultLoginHeadline,
                    LoginSubtitle: sysSettings?.DefaultLoginSubtitle,
                    IdentityProviderMode: "inherit",
                    LoginBrandingJson: sysSettings?.LoginBrandingJson,
                    SlotConfigJson: sysSettings?.SlotConfigJson,
                    DashboardThemeJson: sysSettings?.DashboardThemeJson,
                    AllowAdminThemeOverride: true,
                    AllowedAdminSettingsJson: null,
                    AuthPagesBrandingJson: null,
                    TermsOfServiceUrl: sysSettings?.DefaultTermsOfServiceUrl,
                    PrivacyPolicyUrl: sysSettings?.DefaultPrivacyPolicyUrl,
                    DraftBrandingJson: sysSettings?.DraftBrandingJson,
                    SettingsVersion: sysSettings?.SettingsVersion ?? 0,
                    Mode: "system"
                )
            );
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId);
        if (tenant == null)
            return NoContent();

        var settings = tenant.Settings;
        return Ok(
            new PublicTenantBrandingDto(
                TenantId: _idEncryption.Encrypt(tenant.Id),
                Name: tenant.Name,
                CompanyName: settings?.CompanyName,
                LogoUrl: settings?.LogoUrl,
                FaviconUrl: settings?.FaviconUrl,
                PrimaryColor: settings?.PrimaryColor,
                SecondaryColor: settings?.SecondaryColor,
                LoginHeadline: settings?.LoginHeadline,
                LoginSubtitle: settings?.LoginSubtitle,
                IdentityProviderMode: settings?.IdentityProviderMode ?? "inherit",
                LoginBrandingJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.LoginBrandingJson,
                LoginTextOverridesJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.LoginTextOverridesJson,
                CustomFeaturesJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.CustomFeaturesJson,
                SlotConfigJson: settings?.IsSafeMode == true ? null : settings?.SlotConfigJson,
                DashboardThemeJson: settings?.DashboardThemeJson,
                AllowAdminThemeOverride: settings?.AllowAdminThemeOverride ?? true,
                AllowedAdminSettingsJson: settings?.AllowedAdminSettingsJson,
                AuthPagesBrandingJson: settings?.IsSafeMode == true
                    ? null
                    : settings?.AuthPagesBrandingJson,
                TermsOfServiceUrl: settings?.TermsOfServiceUrl,
                PrivacyPolicyUrl: settings?.PrivacyPolicyUrl,
                IsSafeMode: settings?.IsSafeMode ?? false,
                DraftBrandingJson: settings?.DraftBrandingJson,
                SettingsVersion: settings?.SettingsVersion ?? 0,
                Mode: "my"
            )
        );
    }

    // ═══════════════════════════════════════════════════════════════
    //  TENANT SETTINGS (Self-Service)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get MY tenant settings (current user's tenant)
    /// For the /customization/branding page
    /// </summary>
    [HttpGet("my/settings")]
    [PermissionRequired("tenant_settings.view")]
    [ProducesResponseType(typeof(TenantSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetMyTenantSettings()
    {
        var query = new GetMyTenantSettingsQuery();
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Update MY tenant settings (current user's tenant)
    /// For the /customization/branding page
    /// </summary>
    [HttpPut("my/settings")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMyTenantSettings(
        [FromBody] UpdateTenantSettingsRequest request
    )
    {
        var command = new UpdateMyTenantSettingsCommand(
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
            request.AuthPagesBrandingJson,
            request.DraftAuthPagesBrandingJson,
            request.TermsOfServiceUrl,
            request.PrivacyPolicyUrl
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    //  BRANDING LIFECYCLE (Publish / Draft / Reset / Rollback)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Publish draft branding to live with optimistic concurrency.
    /// Returns 409 if expectedVersion doesn't match current SettingsVersion.
    /// </summary>
    [HttpPost("my/settings/publish")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PublishTenantBranding(
        [FromBody] PublishBrandingRequest request
    )
    {
        var command = new PublishTenantBrandingCommand(request.ExpectedVersion);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess && result.Error.Code == "SETTINGS_VERSION_CONFLICT")
            return Conflict(new { error = result.Error.Message });

        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Discard unpublished draft branding changes.
    /// </summary>
    [HttpDelete("my/settings/draft")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DiscardDraftBranding()
    {
        var result = await _mediator.Send(new DiscardDraftBrandingCommand());
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Toggle safe mode for a tenant (system admin only).
    /// When enabled, all customization is bypassed.
    /// </summary>
    [HttpPut("{id}/safe-mode")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ToggleSafeMode(
        string id,
        [FromBody] ToggleSafeModeRequest request
    )
    {
        var command = new ToggleSafeModeCommand(id, request.Enable);
        var result = await _mediator.Send(command);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Rollback tenant settings to a previous version from audit log.
    /// </summary>
    [HttpPost("my/settings/rollback/{targetVersion:int}")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RollbackTenantSettings(int targetVersion)
    {
        var result = await _mediator.Send(new RollbackTenantSettingsCommand(targetVersion));
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Reset draft branding to a known baseline.
    /// Options: Published (revert to live), GlobalDefault (system defaults), FactoryDefault (nexora-default theme).
    /// </summary>
    [HttpPost("my/settings/reset")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetBranding([FromBody] ResetBrandingRequest request)
    {
        if (!Enum.TryParse<ResetType>(request.Type, true, out var resetType))
            return BadRequest(
                new
                {
                    error = "Invalid reset type. Valid values: Published, GlobalDefault, FactoryDefault",
                }
            );

        var result = await _mediator.Send(new ResetBrandingToDefaultCommand(resetType));
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    //  SETTINGS AUDIT LOG
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get settings version history for the current tenant.
    /// </summary>
    [HttpGet("my/settings/audit-log")]
    [PermissionRequired("tenant_settings.view")]
    [ProducesResponseType(typeof(PagedResult<SettingsAuditLogEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettingsAuditLog(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(new GetSettingsAuditLogQuery(page, pageSize));
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    //  SYSTEM SETTINGS (Platform-wide defaults)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get platform-wide system settings (defaults, layout catalog, slot registry).
    /// System admin only.
    /// </summary>
    [HttpGet("system/settings")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(SystemSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSystemSettings()
    {
        var result = await _mediator.Send(new GetSystemSettingsQuery());
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Update platform-wide system settings.
    /// System admin only.
    /// </summary>
    [HttpPut("system/settings")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateSystemSettings(
        [FromBody] UpdateSystemSettingsCommand request
    )
    {
        var result = await _mediator.Send(request);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    //  ADMIN PERSONAL SETTINGS
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get current admin's personal dashboard preferences.
    /// </summary>
    [HttpGet("admins/my/settings")]
    [ProducesResponseType(typeof(AdminSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAdminSettings()
    {
        var result = await _mediator.Send(new GetMyAdminSettingsQuery());
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Update current admin's personal dashboard preferences.
    /// </summary>
    [HttpPut("admins/my/settings")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateMyAdminSettings(
        [FromBody] UpdateMyAdminSettingsCommand request
    )
    {
        var result = await _mediator.Send(request);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    //  DASHBOARD PRESETS (M11 Dashboard Builder)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get all dashboard presets visible to the current tenant (system + tenant-owned).
    /// </summary>
    [HttpGet("my/dashboard-presets")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(List<DashboardPresetListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboardPresets()
    {
        var query =
            new global::Identity.Application.Commands.DashboardPreset.GetDashboardPresetsQuery();
        var result = await _mediator.Send(query);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Save the current tenant's dashboard theme as a named preset.
    /// </summary>
    [HttpPost("my/dashboard-presets/save")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveDashboardPreset(
        [FromBody] SaveDashboardPresetRequest request
    )
    {
        var command =
            new global::Identity.Application.Commands.DashboardPreset.SaveDashboardPresetCommand(
                request.Name,
                request.Description,
                request.Category,
                request.AccentColor,
                request.TagsJson
            );

        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Apply a dashboard preset to the current tenant's dashboard settings.
    /// </summary>
    [HttpPost("my/dashboard-presets/apply")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ApplyDashboardPreset(
        [FromBody] ApplyDashboardPresetRequest request
    )
    {
        var command =
            new global::Identity.Application.Commands.DashboardPreset.ApplyDashboardPresetCommand(
                request.PresetId
            );

        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
        {
            return result.Error.Code switch
            {
                ErrorCodes.NotFound or ErrorCodes.InvalidId => NotFound(
                    new { error = result.Error.Message }
                ),
                ErrorCodes.Forbidden => StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }
        return NoContent();
    }

    /// <summary>
    /// Delete a tenant-owned dashboard preset (system presets cannot be deleted).
    /// </summary>
    [HttpDelete("my/dashboard-presets/{presetId}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDashboardPreset(string presetId)
    {
        var command =
            new global::Identity.Application.Commands.DashboardPreset.DeleteDashboardPresetCommand(
                presetId
            );
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Code switch
            {
                ErrorCodes.NotFound or ErrorCodes.InvalidId => NotFound(
                    new { error = result.Error.Message }
                ),
                ErrorCodes.Forbidden => StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }
        return NoContent();
    }
}
