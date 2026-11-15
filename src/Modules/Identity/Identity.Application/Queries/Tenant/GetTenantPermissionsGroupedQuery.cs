using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Get available permissions for a specific tenant grouped by Module â†’ Category.
/// Backend-driven hierarchy — eliminates client-side useMemo+reduce grouping.
/// Used by RolePermissionsDialog when assigning permissions for a tenant's roles.
/// </summary>
public sealed record GetTenantPermissionsGroupedQuery(string TenantId, string? Search = null)
    : IQuery<Result<List<PermissionModuleGroup>>>;
