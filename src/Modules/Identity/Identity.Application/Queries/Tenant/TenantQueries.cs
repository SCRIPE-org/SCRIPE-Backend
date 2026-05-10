using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

// ═══════════════════════════════════════════════════════════
// TENANT QUERIES
// ═══════════════════════════════════════════════════════════

/// <summary>Get paginated list of tenants.</summary>
public sealed record GetTenantsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ParentTenantId = null
) : IQuery<PagedResult<TenantListResponse>>;

/// <summary>Get a tenant by encrypted ID.</summary>
public sealed record GetTenantByIdQuery(string Id) : IQuery<TenantResponse>;

/// <summary>Get children of a specific tenant.</summary>
public sealed record GetTenantChildrenQuery(
    string ParentTenantId,
    string? Search = null
) : IQuery<List<TenantTreeNode>>;

/// <summary>Get full tenant hierarchy tree.</summary>
public sealed record GetTenantHierarchyQuery(string? RootTenantId = null)
    : IQuery<List<TenantTreeNode>>;

/// <summary>Get admins for a specific tenant (paginated).</summary>
public sealed record GetTenantAdminsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<AdminListResponse>>;

/// <summary>Get roles for a specific tenant (paginated).</summary>
public sealed record GetTenantRolesQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<RoleListResponse>>;

/// <summary>Get available permissions for a specific tenant.</summary>
public sealed record GetTenantPermissionsQuery(
    string TenantId,
    string? Search = null
) : IQuery<List<PermissionResponse>>;

/// <summary>Get dashboard statistics for a tenant.</summary>
public sealed record GetTenantStatsQuery(string TenantId) : IQuery<TenantStatsResponse>;

/// <summary>Get settings for a specific tenant (system admin view).</summary>
public sealed record GetTenantSettingsQuery(string TenantId) : IQuery<TenantSettingsResponse>;

/// <summary>Get settings for the current user's tenant (self-service).</summary>
public sealed record GetMyTenantSettingsQuery() : IQuery<TenantSettingsResponse>;

/// <summary>Get children of the current user's tenant (paginated).</summary>
public sealed record GetMyChildrenQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<TenantTreeNode>>;

/// <summary>Get the current user's tenant and its children as a flat list.</summary>
public sealed record GetMyTenantAndChildrenQuery(
    string? Search = null
) : IQuery<List<TenantTreeNode>>;

/// <summary>Get available permissions for tenant creation (subset of parent's permissions).</summary>
public sealed record GetAvailablePermissionsForTenantCreationQuery(
    string? ParentTenantId = null,
    string? Search = null
) : IQuery<List<PermissionResponse>>;

/// <summary>
/// Resolve tenant branding by domain or code for pre-authentication display.
/// Anonymous — no authentication required.
/// </summary>
public sealed record ResolveTenantByDomainQuery(
    string? DomainName = null,
    string? Code = null,
    string? Page = null
) : IQuery<PublicTenantBrandingDto>;

// ═══════════════════════════════════════════════════════════
// CUSTOMIZATION QUERIES
// ═══════════════════════════════════════════════════════════

/// <summary>Get system-level customization settings.</summary>
public sealed record GetSystemSettingsQuery() : IQuery<SystemSettingsResponse>;

/// <summary>Get current admin's personal settings.</summary>
public sealed record GetMyAdminSettingsQuery() : IQuery<AdminSettingsResponse>;

/// <summary>Get paginated settings audit log for the current tenant.</summary>
public sealed record GetSettingsAuditLogQuery(int Page = 1, int PageSize = 20) : IQuery<PagedResult<SettingsAuditLogEntry>>;
