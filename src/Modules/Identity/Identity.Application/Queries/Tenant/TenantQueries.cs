using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Get tenants query with pagination
/// </summary>
public sealed record GetTenantsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ParentTenantId = null
) : IQuery<PagedResult<TenantListResponse>>;

/// <summary>
/// Get tenant by ID query
/// </summary>
public sealed record GetTenantByIdQuery(string Id) : IQuery<TenantResponse>;

/// <summary>
/// Get tenant hierarchy tree query
/// </summary>
public sealed record GetTenantHierarchyQuery(string? RootTenantId = null)
    : IQuery<List<TenantTreeNode>>;

/// <summary>
/// Get admins for a specific tenant (drill-down)
/// Requires: tenants.view_admins permission
/// </summary>
public sealed record GetTenantAdminsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<AdminListResponse>>;

/// <summary>
/// Get roles for a specific tenant (drill-down)
/// Requires: tenants.view_roles permission
/// </summary>
public sealed record GetTenantRolesQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<RoleListResponse>>;

/// <summary>
/// Get statistics for a specific tenant (dashboard)
/// Requires: tenants.view permission
/// </summary>
public sealed record GetTenantStatsQuery(string TenantId) : IQuery<TenantStatsResponse>;

/// <summary>
/// Get direct children of the current user's tenant
/// For /tenants page - shows only MY direct children (not my own tenant)
/// Requires: tenants.view permission
/// </summary>
public sealed record GetMyChildrenQuery(int Page = 1, int PageSize = 10, string? Search = null)
    : IQuery<PagedResult<TenantTreeNode>>;

/// <summary>
/// Get current user's tenant AND all children tenants
/// For Admin Transfer dialog - user can transfer admins to their own tenant or any children
/// System admins get a "System" pseudo-tenant with null ID (for promoting to super admin)
/// Requires: admins.transfer permission
/// </summary>
public sealed record GetMyTenantAndChildrenQuery(string? Search = null)
    : IQuery<List<TenantTreeNode>>;

/// <summary>
/// Get direct children of a specific tenant
/// For /tenants/{id}/children tab - shows only DIRECT children of specified parent
/// Requires: tenants.view permission
/// </summary>
public sealed record GetTenantChildrenQuery(string ParentTenantId, string? Search = null)
    : IQuery<List<TenantTreeNode>>;

/// <summary>
/// Get settings for a specific tenant
/// Requires: tenants.view permission
/// </summary>
public sealed record GetTenantSettingsQuery(string TenantId)
    : IQuery<TenantSettingsResponse>,
        ICacheable
{
    public string CacheKey => $"TenantSettings:{TenantId}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

/// <summary>
/// Update settings for a specific tenant
/// Requires: tenants.update permission
/// </summary>
public sealed record UpdateTenantSettingsCommand(
    string TenantId,
    int? MaxAdmins,
    int? MaxRoles,
    int? MaxSubTenants,
    int? PasswordMinLength,
    bool? PasswordRequireUppercase,
    bool? PasswordRequireNumber,
    bool? PasswordRequireSpecial,
    int? PasswordExpiryDays,
    int? LoginLockoutThreshold,
    int? LoginLockoutMinutes,
    bool? Require2FA,
    int? AuditRetentionDays,
    bool? AuditEnabled,
    string? LogoUrl,
    string? PrimaryColor,
    string? CompanyName,
    string? SecondaryColor,
    string? FaviconUrl,
    string? LoginHeadline,
    string? LoginSubtitle,
    string? IdentityProviderMode,
    // Customization system
    string? LoginBrandingJson = null,
    string? DashboardThemeJson = null,
    string? AllowedLayoutsJson = null,
    bool? AllowAdminThemeOverride = null,
    string? AllowedAdminSettingsJson = null,
    string? DraftBrandingJson = null,
    string? LoginTextOverridesJson = null,
    string? CustomFeaturesJson = null,
    string? SlotConfigJson = null,
    string? AuthPagesBrandingJson = null,
    string? DraftAuthPagesBrandingJson = null,
    string? TermsOfServiceUrl = null,
    string? PrivacyPolicyUrl = null
) : Core.Application.Messaging.ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
}

/// <summary>
/// Get MY tenant settings (current user's tenant)
/// Requires: tenant_settings.view permission
/// Uses ICurrentUser.TenantId to determine which tenant
/// </summary>
public sealed record GetMyTenantSettingsQuery() : IQuery<TenantSettingsResponse>, ICacheable
{
    public string CacheKey => "TenantSettings:my";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

/// <summary>
/// Update MY tenant settings (current user's tenant)
/// Requires: tenant_settings.update permission
/// Uses ICurrentUser.TenantId to determine which tenant
/// </summary>
public sealed record UpdateMyTenantSettingsCommand(
    int? MaxAdmins,
    int? MaxRoles,
    int? MaxSubTenants,
    int? PasswordMinLength,
    bool? PasswordRequireUppercase,
    bool? PasswordRequireNumber,
    bool? PasswordRequireSpecial,
    int? PasswordExpiryDays,
    int? LoginLockoutThreshold,
    int? LoginLockoutMinutes,
    bool? Require2FA,
    int? AuditRetentionDays,
    bool? AuditEnabled,
    string? LogoUrl,
    string? PrimaryColor,
    string? CompanyName,
    string? SecondaryColor,
    string? FaviconUrl,
    string? LoginHeadline,
    string? LoginSubtitle,
    string? IdentityProviderMode,
    // Customization system
    string? LoginBrandingJson = null,
    string? DashboardThemeJson = null,
    string? AllowedLayoutsJson = null,
    bool? AllowAdminThemeOverride = null,
    string? AllowedAdminSettingsJson = null,
    string? DraftBrandingJson = null,
    string? LoginTextOverridesJson = null,
    string? CustomFeaturesJson = null,
    string? SlotConfigJson = null,
    string? AuthPagesBrandingJson = null,
    string? DraftAuthPagesBrandingJson = null,
    string? TermsOfServiceUrl = null,
    string? PrivacyPolicyUrl = null
) : Core.Application.Messaging.ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
}

/// <summary>
/// Resolve a tenant by its custom domain/subdomain for pre-authentication branding.
/// This is a PUBLIC, ANONYMOUS query — no authentication required.
/// </summary>
public sealed record ResolveTenantByDomainQuery(string? DomainName, string? Code = null, string? Page = null)
    : IQuery<PublicTenantBrandingDto>;

// ===== CUSTOMIZATION SYSTEM COMMANDS =====

/// <summary>
/// Publish draft branding to live. Optimistic concurrency via ExpectedVersion.
/// Returns 409 if ExpectedVersion doesn't match current SettingsVersion.
/// Requires: tenant_settings.update permission.
/// </summary>
public sealed record PublishTenantBrandingCommand(int ExpectedVersion)
    : Core.Application.Messaging.ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
}

/// <summary>
/// Discard unpublished draft branding changes.
/// Requires: tenant_settings.update permission.
/// </summary>
public sealed record DiscardDraftBrandingCommand()
    : Core.Application.Messaging.ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
}

/// <summary>
/// Rollback tenant settings to a specific version from audit log.
/// Requires: tenant_settings.update permission.
/// </summary>
public sealed record RollbackTenantSettingsCommand(int TargetVersion)
    : Core.Application.Messaging.ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
}

/// <summary>
/// Toggle safe mode for a specific tenant.
/// When enabled, all customization is bypassed and platform defaults are used.
/// Requires: tenants.update permission (system admin only).
/// </summary>
public sealed record ToggleSafeModeCommand(string TenantId, bool Enable)
    : Core.Application.Messaging.ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
}

/// <summary>
/// Get settings version history for the current tenant.
/// Requires: tenant_settings.view permission.
/// </summary>
public sealed record GetSettingsAuditLogQuery(int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<SettingsAuditLogEntry>>;

/// <summary>
/// DTO for settings audit log entries
/// </summary>
public record SettingsAuditLogEntry
{
    public int VersionNumber { get; init; }
    public string ChangeType { get; init; } = null!;
    public string? ChangedByAdminName { get; init; }
    public DateTime ChangedAt { get; init; }
}

// ===== SYSTEM SETTINGS (platform defaults) =====

/// <summary>
/// Get platform-wide system settings (defaults, layout catalog, slot registry).
/// Requires: system admin.
/// </summary>
public sealed record GetSystemSettingsQuery() : IQuery<SystemSettingsResponse>;

/// <summary>
/// Update platform-wide system settings.
/// Requires: system admin.
/// </summary>
public sealed record UpdateSystemSettingsCommand(
    string? DefaultThemeJson = null,
    string? LayoutCatalogJson = null,
    string? SlotRegistryJson = null,
    // Login branding defaults
    string? LoginBrandingJson = null,
    string? SlotConfigJson = null,
    string? DraftBrandingJson = null,
    string? DefaultCompanyName = null,
    string? DefaultLogoUrl = null,
    string? DefaultFaviconUrl = null,
    string? DefaultLoginHeadline = null,
    string? DefaultLoginSubtitle = null,
    string? DefaultPrimaryColor = null,
    string? DefaultSecondaryColor = null,
    string? DefaultTermsOfServiceUrl = null,
    string? DefaultPrivacyPolicyUrl = null,
    string? DashboardThemeJson = null
) : Core.Application.Messaging.ICommand;

/// <summary>
/// DTO for system settings response
/// </summary>
public record SystemSettingsResponse
{
    public string? DefaultThemeJson { get; init; }
    public string? LayoutCatalogJson { get; init; }
    public string? SlotRegistryJson { get; init; }
    // Login branding defaults
    public string? LoginBrandingJson { get; init; }
    public string? SlotConfigJson { get; init; }
    public string? DraftBrandingJson { get; init; }
    public string? DefaultCompanyName { get; init; }
    public string? DefaultLogoUrl { get; init; }
    public string? DefaultFaviconUrl { get; init; }
    public string? DefaultLoginHeadline { get; init; }
    public string? DefaultLoginSubtitle { get; init; }
    public string? DefaultPrimaryColor { get; init; }
    public string? DefaultSecondaryColor { get; init; }
    public string? DefaultTermsOfServiceUrl { get; init; }
    public string? DefaultPrivacyPolicyUrl { get; init; }
    public string? DashboardThemeJson { get; init; }
    public int SettingsVersion { get; init; }
}

// ===== ADMIN PREFERENCES =====

/// <summary>
/// Get current admin's personal dashboard preferences.
/// </summary>
public sealed record GetMyAdminSettingsQuery() : IQuery<AdminSettingsResponse>;

/// <summary>
/// Update current admin's personal dashboard preferences.
/// </summary>
public sealed record UpdateMyAdminSettingsCommand(string? AdminSettingsJson)
    : Core.Application.Messaging.ICommand;

/// <summary>
/// DTO for admin settings response
/// </summary>
public record AdminSettingsResponse
{
    public string? AdminSettingsJson { get; init; }
}

/// <summary>
/// Get available permissions for creating a child tenant
/// - If parentId is null and user is system admin → all permissions
/// - If parentId is null and user is tenant admin → user's tenant permissions
/// - If parentId is set → that parent tenant's permissions
/// Requires: tenants.create permission
/// </summary>
public sealed record GetAvailablePermissionsForTenantCreationQuery(
    string? ParentTenantId = null,
    string? Search = null
) : IQuery<List<PermissionResponse>>;

/// <summary>
/// Get permissions available to a specific tenant by ID
/// Used by RolePermissionsDialog when assigning permissions to roles
/// Requires: tenants.view permission
/// </summary>
public sealed record GetTenantPermissionsQuery(string TenantId, string? Search = null)
    : IQuery<List<PermissionResponse>>;
