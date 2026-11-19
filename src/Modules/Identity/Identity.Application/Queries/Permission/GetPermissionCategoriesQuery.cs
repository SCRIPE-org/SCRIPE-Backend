using Core.Application.Caching;
using Core.Application.Common;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get all permission categories
/// </summary>
public sealed record GetPermissionCategoriesQuery() : IQuery<Result<List<string>>>, ICacheable
{
    /// <summary>Gets the cache key identifying the cached result for this query.</summary>
    public string CacheKey => "Permissions:categories";

    /// <summary>Gets the duration for which the cached query result remains valid.</summary>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}
