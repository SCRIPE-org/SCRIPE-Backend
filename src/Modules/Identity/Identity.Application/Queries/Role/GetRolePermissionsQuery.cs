using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get role's permissions — cached for 10 minutes
/// </summary>
public sealed record GetRolePermissionsQuery(string RoleId)
    : IQuery<Result<List<RolePermissionResponse>>>,
        ICacheable
{
    /// <summary>Gets the cache key identifying the cached result for this query.</summary>
    public string CacheKey => $"Roles:permissions:{GetRoleByIdQuery.NormalizeToken(RoleId)}";

    /// <summary>Gets the duration for which the cached query result remains valid.</summary>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
