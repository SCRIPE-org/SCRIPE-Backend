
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
[Route("api/v{version:apiVersion}/customization")]
[BelongsToModule("Customization")]
[AdminOnly]
public class CustomizationController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILogger<CustomizationController> _logger;

    public CustomizationController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILogger<CustomizationController> logger
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _logger = logger;
    }

    // ═══════════════════════════════════════════════════════════════
    //  PRE-AUTH DOMAIN RESOLUTION (Anonymous)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Resolve a tenant by domain or code for pre-authentication branding.
    /// Supports: ?domain=acme.scripe.org (production) or ?code=ACME (dev fallback).
    /// PUBLIC — no authentication required.
    /// </summary>
    [HttpGet("resolve")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PublicTenantBrandingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResolveTenantByDomain(
        [FromQuery] string? domain = null,
        [FromQuery] string? code = null,
        [FromQuery] string? page = null,
        CancellationToken ct = default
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

        if (!result.IsSuccess)
        {
            return NotFound(new { error = result.Error.Message });
        }

        var branding = await ResolveDownloadableBrandingAsync(result.Value, ct);
        return Ok(branding);
    }

    /// <summary>
    /// The caller here has no Authorization header by definition (this action is
    /// [AllowAnonymous], reached by a pre-login visitor) so a raw LogoUrl/FaviconUrl
    /// path would 404 against /api/files/* (JWT-gated) and against
    /// DownloadsController.CreateSession (requires [Authorize] + medias.view).
    /// Mint a download session for each branding image server-side instead and hand
    /// back the session URL — this endpoint is trusted to expose exactly these
    /// already-public-by-design assets (they render on the same unauthenticated
    /// login page today as raw &lt;img&gt; src values). It does not widen who can
    /// mint a session for an arbitrary path: CreateSession's own auth requirement is
    /// untouched, and this goes straight to IDownloadService (the same internal
    /// service CreateSession/CreateDownloadSessionCommand delegate to) rather than
    /// through the command pipeline, because AstraFlow's FeatureCheckBehavior
    /// rejects any IRequireFeature command from a tenant-less caller — which every
    /// anonymous pre-login visitor is by definition — before it would ever reach
    /// CreateDownloadSessionCommand's handler.
    /// </summary>
    private async Task<PublicTenantBrandingDto> ResolveDownloadableBrandingAsync(
        PublicTenantBrandingDto branding,
        CancellationToken ct)
    {
        var logoUrl = await ToDownloadSessionUrlAsync(branding.LogoUrl, ct);
        var faviconUrl = await ToDownloadSessionUrlAsync(branding.FaviconUrl, ct);

        if (logoUrl == branding.LogoUrl && faviconUrl == branding.FaviconUrl)
        {
            return branding;
        }

        return branding with { LogoUrl = logoUrl, FaviconUrl = faviconUrl };
    }

    /// <summary>
    /// Mints a download session for a single branding image path. Falls back to
    /// returning the original value untouched — never blocks the whole branding
    /// response — if there is nothing to convert or the session mint fails.
    /// </summary>
    private async Task<string?> ToDownloadSessionUrlAsync(string? filePath, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return filePath;
        }

        // Already an absolute (e.g. cloud/blob storage) URL — there is nothing for
        // the local session-based flow to gate; the frontend can load it directly.
        if (filePath.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || filePath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return filePath;
        }

        try
        {
            var sessionId = await _downloadService.CreateDownloadSessionAsync(
                filePath, TimeSpan.FromHours(24), ct);
            return $"/api/v1/downloads/session/{sessionId}";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to mint an anonymous download session for branding asset {FilePath} — returning the raw path instead.",
                filePath);
            return filePath;
        }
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
    [HttpGet("branding")]
    [ProducesResponseType(typeof(PublicTenantBrandingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTenantBranding()
    {
        var result = await _mediator.Send(new GetMyTenantBrandingQuery());
        return result.IsSuccess ? Ok(result.Value) : NoContent();
    }

    // ═══════════════════════════════════════════════════════════════
    //  TENANT SETTINGS (Self-Service)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get MY tenant settings (current user's tenant)
    /// For the /customization/branding page
    /// </summary>
    [HttpGet("settings")]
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
    [HttpPut("settings")]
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
    [HttpPost("settings/publish")]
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
    [HttpDelete("settings/draft")]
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
    [HttpPost("settings/rollback/{targetVersion:int}")]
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
    /// Options: Published (revert to live), GlobalDefault (system defaults), FactoryDefault (scripe-default theme).
    /// </summary>
    [HttpPost("settings/reset")]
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
    [HttpGet("settings/audit-log")]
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
    [HttpGet("admins/settings")]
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
    [HttpPut("admins/settings")]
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
    [HttpGet("dashboard-presets")]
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
    [HttpPost("dashboard-presets/save")]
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
    [HttpPost("dashboard-presets/apply")]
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
    [HttpDelete("dashboard-presets/{presetId}")]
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
