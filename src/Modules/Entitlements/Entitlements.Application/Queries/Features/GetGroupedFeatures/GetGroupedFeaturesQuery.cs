using Entitlements.Application.Queries.Features.GetGroupedFeatures;
using Core.Application.Common;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Features.GetGroupedFeatures;

/// <summary>
/// Get ALL features grouped by Module → Category.
/// Returns the full catalog — no pagination, no client-side grouping.
/// Used by the Feature Catalog page and Edition Detail features tab.
/// </summary>
public sealed record GetGroupedFeaturesQuery(string? Search = null)
    : IQuery<Result<List<FeatureModuleGroup>>>,
        ICacheable
{
    public string CacheKey => $"Features:grouped:{Search ?? "none"}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
