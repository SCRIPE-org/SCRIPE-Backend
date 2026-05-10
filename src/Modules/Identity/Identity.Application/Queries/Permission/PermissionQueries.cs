using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get all permissions with optional filtering
/// </summary>
public sealed record GetPermissionsQuery(string? Category = null, string? Search = null)
    : IQuery<List<PermissionResponse>>,
        ICacheable
{
    public string CacheKey => $"Permissions:all:{Category ?? "all"}:{Search ?? "none"}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}

/// <summary>
/// Get current user's assigned permissions
/// </summary>
public sealed record GetMyPermissionsQuery(string? Category = null, string? Search = null)
    : IQuery<List<PermissionResponse>>;

/// <summary>
/// Get permission by ID
/// </summary>
public sealed record GetPermissionByIdQuery(string Id) : IQuery<PermissionResponse>;

/// <summary>
/// Get all permission categories
/// </summary>
public sealed record GetPermissionCategoriesQuery() : IQuery<List<string>>, ICacheable
{
    public string CacheKey => "Permissions:categories";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}
