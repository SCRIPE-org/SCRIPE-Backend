using Core.Application.Common;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>
/// Get features with pagination
/// </summary>
public sealed record GetFeaturesQuery(
int Page = 1,
int PageSize = 20,
string? Search = null
) : IRequest<Result<PagedResult<FeatureListResponse>>>;

/// <summary>
/// Get feature by ID — cached for 10 minutes
/// </summary>
public sealed record GetFeatureByIdQuery(string Id) : IRequest<Result<FeatureResponse>>, ICacheable
{
    public string CacheKey => $"Features:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

/// <summary>
/// Get ALL features grouped by Module → Category.
/// Returns the full catalog — no pagination, no client-side grouping.
/// Used by the Feature Catalog page and Edition Detail features tab.
/// </summary>
public sealed record GetGroupedFeaturesQuery(string? Search = null)
    : IRequest<Result<List<FeatureModuleGroup>>>,
        ICacheable
{
    public string CacheKey => $"Features:grouped:{Search ?? "none"}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}

