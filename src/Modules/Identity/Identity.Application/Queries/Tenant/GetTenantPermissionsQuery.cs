using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Tenant;

/// <summary>Get available permissions for a specific tenant.</summary>
public sealed record GetTenantPermissionsQuery(string TenantId, string? Search = null)
    : IQuery<Result<List<PermissionResponse>>>;
