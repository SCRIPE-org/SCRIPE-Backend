using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get current user's assigned permissions
/// </summary>
public sealed record GetEffectivePermissionsQuery(string? Category = null, string? Search = null)
    : IQuery<Result<List<PermissionResponse>>>;
