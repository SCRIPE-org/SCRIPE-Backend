using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// TENANT QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Get paginated list of tenants.</summary>
/// <summary>
/// Represents the GetTenantsQuery type.
/// </summary>
public sealed record GetTenantsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ParentTenantId = null
) : IQuery<Result<PagedResult<TenantListResponse>>>;

/// <summary>Get a tenant by encrypted ID.</summary>
/// <summary>
/// Represents the GetTenantByIdQuery type.
/// </summary>
public sealed record GetTenantByIdQuery(string Id) : IQuery<Result<TenantResponse>>;

/// <summary>Get children of a specific tenant.</summary>
/// <summary>
/// Represents the GetTenantChildrenQuery type.
/// </summary>
public sealed record GetTenantChildrenQuery(string ParentTenantId, string? Search = null)
    : IQuery<Result<List<TenantTreeNode>>>;

/// <summary>Get full tenant hierarchy tree.</summary>
/// <summary>
/// Represents the GetTenantHierarchyQuery type.
/// </summary>
public sealed record GetTenantHierarchyQuery(string? RootTenantId = null)
    : IQuery<Result<List<TenantTreeNode>>>;

/// <summary>Get admins for a specific tenant (paginated).</summary>
/// <summary>
/// Represents the GetTenantAdminsQuery type.
/// </summary>
public sealed record GetTenantAdminsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<AdminListResponse>>>;

/// <summary>Get roles for a specific tenant (paginated).</summary>
/// <summary>
/// Represents the GetTenantRolesQuery type.
/// </summary>
public sealed record GetTenantRolesQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<RoleListResponse>>>;

/// <summary>Get available permissions for a specific tenant.</summary>
/// <summary>
/// Represents the GetTenantPermissionsQuery type.
/// </summary>
public sealed record GetTenantPermissionsQuery(string TenantId, string? Search = null)
    : IQuery<Result<List<PermissionResponse>>>;

/// <summary>
/// Get available permissions for a specific tenant grouped by Module â†’ Category.
/// Backend-driven hierarchy — eliminates client-side useMemo+reduce grouping.
/// Used by RolePermissionsDialog when assigning permissions for a tenant's roles.
/// </summary>
public sealed record GetTenantPermissionsGroupedQuery(string TenantId, string? Search = null)
    : IQuery<Result<List<PermissionModuleGroup>>>;

/// <summary>Get dashboard statistics for a tenant.</summary>
/// <summary>
/// Represents the GetTenantStatsQuery type.
/// </summary>
public sealed record GetTenantStatsQuery(string TenantId) : IQuery<Result<TenantStatsResponse>>;

/// <summary>Get settings for a specific tenant (system admin view).</summary>
/// <summary>
/// Represents the GetTenantSettingsQuery type.
/// </summary>
public sealed record GetTenantSettingsQuery(string TenantId)
    : IQuery<Result<TenantSettingsResponse>>;

/// <summary>Get settings for the current user's tenant (self-service).</summary>
/// <summary>
/// Represents the GetCurrentTenantSettingsQuery type.
/// </summary>
public sealed record GetCurrentTenantSettingsQuery() : IQuery<Result<TenantSettingsResponse>>;

/// <summary>Get children of the current user's tenant (paginated).</summary>
/// <summary>
/// Represents the GetCurrentTenantChildrenQuery type.
/// </summary>
public sealed record GetCurrentTenantChildrenQuery(int Page = 1, int PageSize = 20, string? Search = null)
    : IQuery<Result<PagedResult<TenantTreeNode>>>;

/// <summary>Get the current user's tenant and its children as a flat list.</summary>
/// <summary>
/// Represents the GetCurrentTenantHierarchyQuery type.
/// </summary>
public sealed record GetCurrentTenantHierarchyQuery(string? Search = null)
    : IQuery<Result<List<TenantTreeNode>>>;

/// <summary>Get available permissions for tenant creation (subset of parent's permissions).</summary>
/// <summary>
/// Represents the GetAvailablePermissionsForTenantCreationQuery type.
/// </summary>
public sealed record GetAvailablePermissionsForTenantCreationQuery(
    string? ParentTenantId = null,
    string? Search = null
) : IQuery<Result<List<PermissionResponse>>>;

/// <summary>
/// Resolve tenant branding by domain or code for pre-authentication display.
/// Anonymous — no authentication required.
/// </summary>
public sealed record ResolveTenantByDomainQuery(
    string? DomainName = null,
    string? Code = null,
    string? Page = null
) : IQuery<Result<PublicTenantBrandingDto>>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// CUSTOMIZATION QUERIES
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Get system-level customization settings.</summary>
/// <summary>
/// Represents the GetSystemSettingsQuery type.
/// </summary>
public sealed record GetSystemSettingsQuery() : IQuery<Result<SystemSettingsResponse>>;

/// <summary>Get current admin's personal settings.</summary>
/// <summary>
/// Represents the GetCurrentAdminSettingsQuery type.
/// </summary>
public sealed record GetCurrentAdminSettingsQuery() : IQuery<Result<AdminSettingsResponse>>;

/// <summary>Get paginated settings audit log for the current tenant.</summary>
/// <summary>
/// Represents the GetSettingsAuditLogQuery type.
/// </summary>
public sealed record GetSettingsAuditLogQuery(int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<SettingsAuditLogEntry>>>;

/// <summary>Get count of descendant tenants.</summary>
/// <summary>
/// Represents the GetTenantDescendantCountQuery type.
/// </summary>
public sealed record GetTenantDescendantCountQuery(string Id) : IQuery<Result<int>>;

/// <summary>Get branding settings for current user's tenant.</summary>
/// <summary>
/// Represents the GetCurrentTenantBrandingQuery type.
/// </summary>
public sealed record GetCurrentTenantBrandingQuery() : IQuery<Result<PublicTenantBrandingDto>>;
