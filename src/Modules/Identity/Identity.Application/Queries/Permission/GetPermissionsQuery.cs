using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get all permissions with optional filtering
/// </summary>
public sealed record GetPermissionsQuery(string? Category = null, string? Search = null)
    : IQuery<Result<List<PermissionResponse>>>,
        ICacheable
{
    /// <summary>Gets the cache key identifying the cached result for this query.</summary>
    public string CacheKey => $"Permissions:all:{Category ?? "all"}:{Search ?? "none"}";

    /// <summary>Gets the duration for which the cached query result remains valid.</summary>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}
