using Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitionsGrouped;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitionsGrouped;

/// <summary>
/// Get all active feature definitions for a tenant grouped by Category.
/// Backend-driven grouping — eliminates client-side useMemo+reduce in FeaturesTab and FeatureCatalogPicker.
/// Returns List&lt;TenantFeatureDefinitionCategoryGroupResponse&gt; ordered by Category name, then by SortOrder.
/// </summary>
public sealed record GetActiveTenantFeatureDefinitionsGroupedQuery(string TenantId)
    : IQuery<Result<IReadOnlyList<TenantFeatureDefinitionCategoryGroupResponse>>>;
