using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitionsGrouped;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitionsGrouped;

/// <summary>
/// Returns all active feature definitions for a tenant grouped by Category on the backend.
/// Eliminates client-side useMemo+reduce grouping in:
///   - FeaturesTab.tsx (tenant-plans) — groupedByCategory
///   - FeatureCatalogPicker.tsx — grouped
/// Single-level grouping: Category → Definitions[] (TenantFeatureDefinitions have no Module layer).
/// </summary>
public sealed class GetActiveTenantFeatureDefinitionsGroupedQueryHandler
    : IRequestHandler<
        GetActiveTenantFeatureDefinitionsGroupedQuery,
        Result<IReadOnlyList<TenantFeatureDefinitionCategoryGroupResponse>>
    >
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;

    public GetActiveTenantFeatureDefinitionsGroupedQueryHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc
    )
    {
        _repo = repo;
        _enc = enc;
    }

    public async Task<Result<IReadOnlyList<TenantFeatureDefinitionCategoryGroupResponse>>> Handle(
        GetActiveTenantFeatureDefinitionsGroupedQuery request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        var tenantId = decryptedTenantId.Value;
        var items = await _repo.GetAllActiveAsync(tenantId, ct);

        // Group by Category on the backend — eliminates client-side reduce
        var grouped = items
            .OrderBy(f => f.SortOrder)
            .GroupBy(f => string.IsNullOrWhiteSpace(f.Category) ? "General" : f.Category)
            .OrderBy(g => g.Key)
            .Select(g => new TenantFeatureDefinitionCategoryGroupResponse(
                g.Key,
                g.Select(f => new TenantFeatureDefinitionListResponse(
                        _enc.Encrypt(f.Id),
                        f.Key,
                        f.DisplayNameEn,
                        f.DisplayNameAr,
                        f.ValueType.ToString(),
                        f.DefaultValue,
                        f.Category,
                        f.SortOrder,
                        f.IsActive,
                        0, // No plan count for picker — performance optimization
                        f.CreatedAt
                    ))
                    .ToList()
            ))
            .ToList();

        return Result.Success<IReadOnlyList<TenantFeatureDefinitionCategoryGroupResponse>>(grouped);
    }
}
