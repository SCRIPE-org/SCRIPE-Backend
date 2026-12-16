using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Get role by ID — cached for 10 minutes
/// </summary>
public sealed record GetRoleByIdQuery(string Id) : IQuery<Result<RoleResponse>>, ICacheable
{
    /// <summary>Gets the cache key identifying the cached result for this query.</summary>
    public string CacheKey => $"Roles:{NormalizeToken(Id)}";

    internal static string NormalizeToken(string? token) =>
        (token ?? string.Empty).Trim().Replace('+', '-').Replace('/', '_').TrimEnd('=');

    /// <summary>Gets the duration for which the cached query result remains valid.</summary>
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
