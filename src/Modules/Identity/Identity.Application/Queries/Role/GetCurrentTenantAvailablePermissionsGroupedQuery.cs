using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get available permissions for the current user's tenant, grouped by Module â†’ Category.
/// Super admin receives full catalog; tenant admin receives tenant's permission pool.
/// Used by the Role Detail page — no client-side grouping needed.
/// </summary>
public sealed record GetCurrentTenantAvailablePermissionsGroupedQuery(string? Search = null)
    : IQuery<Result<List<PermissionModuleGroup>>>;
