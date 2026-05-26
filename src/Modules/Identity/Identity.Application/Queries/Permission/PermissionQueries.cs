using Core.Application.Caching;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Permission;
using Core.Application.Common;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Get all permissions with optional filtering
/// </summary>
public sealed record GetPermissionsQuery(string? Category = null, string? Search = null)
    : IRequest<Result<List<PermissionResponse>>>,
        ICacheable
{
    public string CacheKey => $"Permissions:all:{Category ?? "all"}:{Search ?? "none"}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}

/// <summary>
/// Get current user's assigned permissions
/// </summary>
public sealed record GetMyPermissionsQuery(string? Category = null, string? Search = null)
    : IRequest<Result<List<PermissionResponse>>>;

/// <summary>
/// Get permission by ID
/// </summary>
public sealed record GetPermissionByIdQuery(string Id) : IRequest<Result<PermissionResponse>>;

/// <summary>
/// Get all permission categories
/// </summary>
public sealed record GetPermissionCategoriesQuery() : IRequest<Result<List<string>>>, ICacheable
{
    public string CacheKey => "Permissions:categories";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}

/// <summary>
/// Get all permissions grouped by Module → Category (used by Permissions page).
/// Respects same catalog/tenant scoping as GetPermissionsQuery.
/// </summary>
public sealed record GetGroupedPermissionsQuery(string? Search = null)
    : IRequest<Result<List<PermissionModuleGroup>>>,
        ICacheable
{
    public string CacheKey => $"Permissions:grouped:{Search ?? "none"}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}
