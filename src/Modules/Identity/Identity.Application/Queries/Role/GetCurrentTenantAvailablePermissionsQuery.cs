using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get available permissions that can be assigned to roles in current user's tenant
/// </summary>
public sealed record GetCurrentTenantAvailablePermissionsQuery(string? Category = null)
    : IQuery<Result<List<PermissionResponse>>>;
