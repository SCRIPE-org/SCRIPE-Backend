using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get all permissions grouped by Module → Category (used by Permissions page).
/// Respects same catalog/tenant scoping as GetPermissionsQuery.
/// </summary>
public sealed record GetGroupedPermissionsQuery(string? Search = null)
    : IQuery<Result<List<PermissionModuleGroup>>>,
        ICacheable
{
    /// <summary>Gets the cache key identifying the cached result for this query.</summary>
    public string CacheKey => $"Permissions:grouped:{Search ?? "none"}";

    /// <summary>Gets the duration for which the cached query result remains valid.</summary>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}
