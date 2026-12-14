using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Entity catalog discovery, effective descriptor resolution, and multi-sheet DAG relationship detection
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Lists all registered Data Exchange entities accessible to the current tenant caller,
    /// including permission flags, remaining quota snapshots, and related multi-sheet entity keys.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Sorted entity summary descriptors, or a validation/feature failure result.</returns>
    public Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> ListEntitiesAsync(
        CancellationToken ct = default
    ) => ListEntitiesAsync(includeQuotas: true, ct);

    /// <summary>
    /// Lists all registered Data Exchange entities accessible to the current tenant caller without mutating persistence.
    /// </summary>
    /// <param name="includeQuotas">When <c>false</c>, skips quota counter and usage count lookups.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Sorted entity summary descriptors, or a validation/feature failure result.</returns>
    public async Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> ListEntitiesAsync(
        bool includeQuotas,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<DataExchangeEntitySummaryDto>>(
                Error.Validation(
                    "DataTransfer.TenantRequired",
                    "Select a tenant context before opening Data Exchange Studio."
                )
            );
        }

        var featureCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        await ResolveFeatureFlagsBatchAsync(
            tenantId,
            ["DataTransfer.Access", "DataTransfer.Import", "DataTransfer.Export"],
            featureCache,
            ct
        );

        if (!featureCache.GetValueOrDefault("DataTransfer.Access"))
        {
            return Result.Failure<IReadOnlyList<DataExchangeEntitySummaryDto>>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange Studio is not enabled for this edition."
                )
            );
        }

        var importStudioEnabled = featureCache.GetValueOrDefault("DataTransfer.Import");
        var exportStudioEnabled = featureCache.GetValueOrDefault("DataTransfer.Export");

        var catalog = await LoadProviderCatalogAsync(
            tenantId,
            importStudioEnabled,
            exportStudioEnabled,
            ct,
            precheckedFeatures: featureCache
        );
        var descriptorsByKey = catalog.ToDictionary(
            e => e.Descriptor.EntityKey,
            e => e.Descriptor,
            StringComparer.OrdinalIgnoreCase
        );
        var accessibleKeys = catalog
            .Where(e => e.CanImport || e.CanExport)
            .Select(e => e.Descriptor.EntityKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        IReadOnlyDictionary<
            string,
            Core.Application.Abstractions.QuotaStatusSnapshot
        >? preloadedQuotas = null;
        var featureLimitCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var liveUsageCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        if (includeQuotas)
        {
            var quotaResourceTypes = catalog
                .Where(e =>
                    (e.CanImport || e.CanExport)
                    && !string.IsNullOrWhiteSpace(e.Descriptor.QuotaResourceType)
                )
                .Select(e => e.Descriptor.QuotaResourceType!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (quotaResourceTypes.Length > 0)
            {
                preloadedQuotas = await _quotaCounter.GetQuotaStatusesByTenantAsync(
                    tenantId,
                    quotaResourceTypes,
                    ct
                );
            }
        }

        var items = new List<DataExchangeEntitySummaryDto>();
        foreach (var entry in catalog)
        {
            if (!entry.CanImport && !entry.CanExport)
                continue;

            var desc = entry.Descriptor;
            var quota = includeQuotas
                ? await GetReadOnlyQuotaSnapshotAsync(
                    tenantId,
                    desc,
                    entry.Provider,
                    preloadedQuotas,
                    featureLimitCache,
                    liveUsageCache,
                    ct
                )
                : (IsEnforced: false, Used: 0, Reserved: 0, MaxLimit: -1, RemainingSlots: -1);

            var relatedMultiSheetKeys = ComputeRelatedMultiSheetEntityKeys(
                desc.EntityKey,
                descriptorsByKey,
                accessibleKeys
            );

            items.Add(
                new DataExchangeEntitySummaryDto(
                    EntityKey: desc.EntityKey,
                    OwningModule: desc.OwningModule,
                    DisplayNameEn: desc.DisplayNameEn,
                    DisplayNameAr: desc.DisplayNameAr,
                    DescriptionEn: desc.DescriptionEn,
                    DescriptionAr: desc.DescriptionAr,
                    SupportsBulkAutoCreateLookup: desc.SupportsBulkAutoCreateLookup,
                    SupportsIdentityOnboardingModes: desc.SupportsIdentityOnboardingModes,
                    SupportedModes: desc.SupportedModes,
                    ParentEntityKeys: desc.ParentEntityKeys,
                    RemainingQuotaSlots: quota.IsEnforced ? quota.RemainingSlots : null,
                    QuotaMaxLimit: quota.IsEnforced ? quota.MaxLimit : null,
                    IsImportFeatureEnabled: entry.IsImportFeatureEnabled,
                    IsExportFeatureEnabled: entry.IsExportFeatureEnabled,
                    CanImport: entry.CanImport,
                    CanExport: entry.CanExport,
                    RelatedMultiSheetEntityKeys: relatedMultiSheetKeys
                )
            );
        }

        var sortedItems = items
            .OrderBy(i => i.OwningModule, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.DisplayNameEn, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success<IReadOnlyList<DataExchangeEntitySummaryDto>>(sortedItems);
    }
}
