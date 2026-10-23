using Entitlements.Application.Queries.Features.GetGroupedFeatures;
using AstraFlow.Mapper;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Queries.Features.GetGroupedFeatures;

/// <summary>
/// Handler for GetGroupedFeaturesQuery.
/// Returns ALL active features grouped by Module → Category on the backend.
/// Used by the Feature Catalog page and Edition Detail features tab.
/// Eliminates all client-side grouping (useMemo groupBy patterns).
/// </summary>
public sealed class GetGroupedFeaturesQueryHandler
    : IRequestHandler<GetGroupedFeaturesQuery, Result<List<FeatureModuleGroup>>>
{
    private readonly IFeatureRepository _repository;
    private readonly IMapper _mapper;

    public GetGroupedFeaturesQueryHandler(IFeatureRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<List<FeatureModuleGroup>>> Handle(
        GetGroupedFeaturesQuery request,
        CancellationToken ct
    )
    {
        var allFeatures = await _repository.GetAllActiveAsync(ct);

        IEnumerable<Feature> filtered = allFeatures.Where(f => f.IsVisibleInUI);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var q = request.Search.Trim();
            filtered = filtered.Where(f =>
                (f.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (f.DisplayNameEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (f.Description?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
            );
        }

        // Group by Module → Category
        var byModule = filtered
            .GroupBy(f => string.IsNullOrWhiteSpace(f.Module) ? "General" : f.Module)
            .OrderBy(g => g.Key);

        var result = new List<FeatureModuleGroup>();

        foreach (var moduleGroup in byModule)
        {
            var byCategory = moduleGroup
                .GroupBy(f => string.IsNullOrWhiteSpace(f.Category) ? "General" : f.Category)
                .OrderBy(g => g.Key);

            var categories = byCategory
                .Select(catGroup =>
                {
                    var features = catGroup
                        .OrderBy(f => f.SortOrder)
                        .Select(f => _mapper.Map<FeatureListResponse>(f))
                        .ToList();

                    return new FeatureCategoryGroup(catGroup.Key, features);
                })
                .ToList();

            result.Add(new FeatureModuleGroup(moduleGroup.Key, categories));
        }

        return result;
    }
}
