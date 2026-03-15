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
    string? IdentityProviderMode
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
    string? IdentityProviderMode
) : Core.Application.Messaging.ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantSettings:"];
}

/// <summary>
/// Resolve a tenant by its custom domain/subdomain for pre-authentication branding.
/// This is a PUBLIC, ANONYMOUS query — no authentication required.
/// </summary>
public sealed record ResolveTenantByDomainQuery(string? DomainName, string? Code = null)
    : IQuery<PublicTenantBrandingDto>;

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
