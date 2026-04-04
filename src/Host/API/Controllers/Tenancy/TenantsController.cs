using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Tenant;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Tenant management endpoints for hierarchy, settings, permissions, roles, admins, and logo uploads.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Identity")]
[AdminOnly]
public class TenantsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;

    public TenantsController(
        IMediator mediator,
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
        [FromQuery] string? page = null)
    {
        if (string.IsNullOrWhiteSpace(domain) && string.IsNullOrWhiteSpace(code))
        {
            return BadRequest(new { error = "Either 'domain' or 'code' query parameter is required" });
        }

        var query = new ResolveTenantByDomainQuery(domain, code, page);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    //  DOMAIN MANAGEMENT
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get all domains for a tenant.
    /// </summary>
    [HttpGet("{id}/domains")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(TenantDomainsListResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantDomains(string id)
    {
        var result = await _mediator.Send(new GetTenantDomainsQuery(id));
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Add a custom domain to a tenant. Requires Tenancy.CustomDomain.Enabled feature.
    /// </summary>
    [HttpPost("{id}/domains")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddTenantDomain(string id, [FromBody] AddTenantDomainRequest request)
    {
        var result = await _mediator.Send(new AddTenantDomainCommand(id, request.Domain));
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetTenantDomains), new { id }, result.Value)
            : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Remove a custom domain from a tenant. Auto-generated domains cannot be removed.
    /// </summary>
    [HttpDelete("{id}/domains/{domainId}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveTenantDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new RemoveTenantDomainCommand(id, domainId));
        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Set a domain as the primary domain for a tenant.
    /// </summary>
    [HttpPut("{id}/domains/{domainId}/primary")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPrimaryDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new SetPrimaryDomainCommand(id, domainId));
        return result.IsSuccess ? NoContent() : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Verify a custom domain's DNS configuration.
    /// </summary>
    [HttpPost("{id}/domains/{domainId}/verify")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(TenantDomainResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyTenantDomain(string id, string domainId)
    {
        var result = await _mediator.Send(new VerifyTenantDomainCommand(id, domainId));
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromError(result.Error));
    }

    /// <summary>
    /// Get paginated list of tenants
    /// </summary>
    [HttpGet]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(PagedResult<TenantListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenants(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? parentTenantId = null
    )
    {
        var query = new GetTenantsQuery(page, pageSize, search, parentTenantId);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get tenant hierarchy tree
    /// </summary>
    [HttpGet("tree")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantHierarchy([FromQuery] string? rootTenantId = null)
    {
        var query = new GetTenantHierarchyQuery(rootTenantId);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get MY direct children tenants (for /tenants page)
    /// Returns ONLY direct children of the current user's tenant
    /// System admins see root-level tenants
    /// </summary>
    [HttpGet("myChildren")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyChildren(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 5,
        [FromQuery] string? search = null
    )
    {
        var query = new GetMyChildrenQuery(page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get MY tenant AND all children tenants (for Admin Transfer dialog)
    /// Returns current user's tenant + all descendants for transfer targets
    /// System admins get a "System" pseudo-tenant option (null ID = Super Admin)
    /// </summary>
    [HttpGet("myTenantAndChildren")]
    [PermissionRequired("admins.transfer")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTenantAndChildren([FromQuery] string? search = null)
    {
        var query = new GetMyTenantAndChildrenQuery(search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get available permissions for creating a child tenant
    /// - If parentId is null: returns current user's tenant permissions (or all for system admin)
    /// - If parentId is set: returns that parent tenant's permissions
    /// </summary>
    [HttpGet("creation-permissions")]
    [PermissionRequired("tenants.create")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCreationPermissions(
        [FromQuery] string? parentId = null,
        [FromQuery] string? search = null
    )
    {
        var query = new GetAvailablePermissionsForTenantCreationQuery(
            ParentTenantId: parentId,
            Search: search
        );
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get permissions available to a specific tenant
    /// Used by RolePermissionsDialog to show only tenant's available permissions
    /// </summary>
    [HttpGet("{id}/permissions")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantPermissions(
        string id,
        [FromQuery] string? search = null
    )
    {
        var query = new GetTenantPermissionsQuery(TenantId: id, Search: search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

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
            return Ok(new PublicTenantBrandingDto(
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
            ));
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId);
        if (tenant == null)
            return NoContent();

        var settings = tenant.Settings;
        return Ok(new PublicTenantBrandingDto(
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
            LoginBrandingJson: settings?.IsSafeMode == true ? null : settings?.LoginBrandingJson,
            LoginTextOverridesJson: settings?.IsSafeMode == true ? null : settings?.LoginTextOverridesJson,
            CustomFeaturesJson: settings?.IsSafeMode == true ? null : settings?.CustomFeaturesJson,
            SlotConfigJson: settings?.IsSafeMode == true ? null : settings?.SlotConfigJson,
            DashboardThemeJson: settings?.DashboardThemeJson,
            AllowAdminThemeOverride: settings?.AllowAdminThemeOverride ?? true,
            AllowedAdminSettingsJson: settings?.AllowedAdminSettingsJson,
            AuthPagesBrandingJson: settings?.IsSafeMode == true ? null : settings?.AuthPagesBrandingJson,
            TermsOfServiceUrl: settings?.TermsOfServiceUrl,
            PrivacyPolicyUrl: settings?.PrivacyPolicyUrl,
            IsSafeMode: settings?.IsSafeMode ?? false,
            DraftBrandingJson: settings?.DraftBrandingJson,
            SettingsVersion: settings?.SettingsVersion ?? 0,
            Mode: "my"
        ));
    }

    /// <summary>
    /// Get MY tenant settings (current user's tenant)
    /// For the /settings/tenant page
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
    /// For the /settings/tenant page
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

    // ===== CUSTOMIZATION SYSTEM ENDPOINTS =====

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
            return BadRequest(new { error = "Invalid reset type. Valid values: Published, GlobalDefault, FactoryDefault" });

        var result = await _mediator.Send(new ResetBrandingToDefaultCommand(resetType));
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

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
        var result = await _mediator.Send(new GetSettingsAuditLogQuery(page, pageSize));
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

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
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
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

    /// <summary>
    /// Get current admin's personal dashboard preferences.
    /// </summary>
    [HttpGet("admins/my/settings")]
    [ProducesResponseType(typeof(AdminSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAdminSettings()
    {
        var result = await _mediator.Send(new GetMyAdminSettingsQuery());
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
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

    /// <summary>
    /// Get direct children of a specific tenant (for sub-tenants tab)
    /// Returns ONLY direct children of the specified parent tenant
    /// </summary>
    [HttpGet("{id}/children")]
    [PermissionRequired("tenants.view_subTenants")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantChildren(string id, [FromQuery] string? search = null)
    {
        var query = new GetTenantChildrenQuery(id, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get tenant by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("tenants.view_details")]
    [ProducesResponseType(typeof(TenantResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenant(string id)
    {
        var query = new GetTenantByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get statistics for a specific tenant (dashboard)
    /// </summary>
    [HttpGet("{id}/stats")]
    [PermissionRequired("tenants.view_details")]
    [ProducesResponseType(typeof(TenantStatsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantStats(string id)
    {
        var query = new GetTenantStatsQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get settings for a specific tenant
    /// </summary>
    [HttpGet("{id}/settings")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(TenantSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantSettings(string id)
    {
        var query = new GetTenantSettingsQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Update settings for a specific tenant
    /// </summary>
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
            request.PrivacyPolicyUrl
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get count of descendant tenants (children + grandchildren etc.)
    /// Used for cascade delete warning
    /// </summary>
    [HttpGet("{id}/descendant-count")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDescendantCount(string id)
    {
        var decryptedId = _idEncryption.Decrypt(id);
        if (decryptedId == Guid.Empty)
        {
            return NotFound(new { error = "Invalid tenant ID" });
        }

        var count = await _tenantRepository.GetDescendantCountAsync(
            decryptedId,
            HttpContext.RequestAborted
        );
        return Ok(count);
    }

    /// <summary>
    /// Get admins for a specific tenant (drill-down)
    /// </summary>
    [HttpGet("{id}/admins")]
    [PermissionRequired("tenants.view_admins")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantAdmins(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        var query = new GetTenantAdminsQuery(id, page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get roles for a specific tenant (drill-down)
    /// </summary>
    [HttpGet("{id}/roles")]
    [PermissionRequired("tenants.view_roles")]
    [ProducesResponseType(typeof(PagedResult<RoleListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantRoles(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        var query = new GetTenantRolesQuery(id, page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create a new tenant with available permissions
    /// Auto-creates {CODE}_SUPER_ADMIN and {CODE}_DEFAULT roles
    /// </summary>
    [HttpPost]
    [PermissionRequired("tenants.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateTenant([FromBody] CreateTenantRequest request)
    {
        var command = new CreateTenantCommand(
            request.Name,
            request.Code,
            request.ParentTenantId,
            request.Description,
            request.Address,
            request.AvailablePermissionIds
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                ErrorType.Forbidden => StatusCode(403, new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/tenants/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// Update a tenant
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTenant(string id, [FromBody] UpdateTenantRequest request)
    {
        var command = new UpdateTenantCommand(
            id,
            request.Name,
            request.Description,
            request.Address,
            request.IsActive ?? true
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete a tenant (soft delete)
    /// Supports cascade deletion of descendant tenants (requires tenants.cascade_delete permission)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("tenants.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteTenant(
        string id,
        [FromQuery] bool cascadeChildren = false
    )
    {
        var command = new DeleteTenantCommand(id, cascadeChildren);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Forbidden => StatusCode(403, new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Update a tenant's available permissions
    /// </summary>
    [HttpPut("{id}/permissions")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateTenantPermissions(
        string id,
        [FromBody] UpdateTenantPermissionsRequest request
    )
    {
        var command = new UpdateTenantPermissionsCommand(id, request.PermissionIds);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Forbidden => StatusCode(403, new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Upload tenant logo
    /// </summary>
    [HttpPost("{id}/logo")]
    [Consumes("multipart/form-data")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadLogo(string id, IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { error = "No file uploaded" });
        }

        using var stream = file.OpenReadStream();
        var command = new UploadTenantLogoCommand(id, stream, file.FileName, file.Length);

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { url = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // DASHBOARD PRESETS (M11 Dashboard Builder)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Get all dashboard presets visible to the current tenant (system + tenant-owned).
    /// </summary>
    [HttpGet("my/dashboard-presets")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(List<DashboardPresetListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboardPresets()
    {
        var query = new Identity.Application.Commands.DashboardPreset.GetDashboardPresetsQuery();
        var result = await _mediator.Send(query);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Save the current tenant's dashboard theme as a named preset.
    /// </summary>
    [HttpPost("my/dashboard-presets/save")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveDashboardPreset([FromBody] SaveDashboardPresetRequest request)
    {
        var command = new Identity.Application.Commands.DashboardPreset.SaveDashboardPresetCommand(
            request.Name,
            request.Description,
            request.Category,
            request.AccentColor,
            request.TagsJson);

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
    public async Task<IActionResult> ApplyDashboardPreset([FromBody] ApplyDashboardPresetRequest request)
    {
        var command = new Identity.Application.Commands.DashboardPreset.ApplyDashboardPresetCommand(
            request.PresetId);

        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
        {
            return result.Error.Code switch
            {
                ErrorCodes.NotFound or ErrorCodes.InvalidId => NotFound(new { error = result.Error.Message }),
                ErrorCodes.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { error = result.Error.Message }),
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
        var command = new Identity.Application.Commands.DashboardPreset.DeleteDashboardPresetCommand(presetId);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Code switch
            {
                ErrorCodes.NotFound or ErrorCodes.InvalidId => NotFound(new { error = result.Error.Message }),
                ErrorCodes.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }
        return NoContent();
    }
}
