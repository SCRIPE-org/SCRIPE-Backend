using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get all permissions with optional filtering.
/// Intentionally uncached across requests so tenant feature overrides and edition changes take effect immediately.
/// </summary>
public sealed record GetPermissionsQuery(string? Category = null, string? Search = null)
    : IQuery<Result<List<PermissionResponse>>>;
