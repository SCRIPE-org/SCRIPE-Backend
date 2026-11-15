using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get available permissions for tenant creation (subset of parent's permissions).</summary>
public sealed record GetAvailablePermissionsForTenantCreationQuery(
    string? ParentTenantId = null,
    string? Search = null
) : IQuery<Result<List<PermissionResponse>>>;
