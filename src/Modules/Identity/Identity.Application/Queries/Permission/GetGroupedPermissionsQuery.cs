using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get all permissions grouped by Module → Category (used by Permissions page).
/// Respects same catalog/tenant scoping as GetPermissionsQuery and evaluates live feature gates per request.
/// </summary>
public sealed record GetGroupedPermissionsQuery(string? Search = null)
    : IQuery<Result<List<PermissionModuleGroup>>>;
