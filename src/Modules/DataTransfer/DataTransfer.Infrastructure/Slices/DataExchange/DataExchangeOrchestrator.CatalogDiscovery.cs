using Core.Application.DataExchange;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Provider catalog assembly and related multi-sheet dependency cluster resolution
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private sealed record ProviderCatalogEntry(
        IEntityDataExchangeProvider Provider,
        DataExchangeEntityDescriptor Descriptor,
        bool IsImportFeatureEnabled,
        bool IsExportFeatureEnabled,
        bool CanImport,
        bool CanExport
    );

    private async Task<List<ProviderCatalogEntry>> LoadProviderCatalogAsync(
        Guid tenantId,
        bool importStudioEnabled,
        bool exportStudioEnabled,
        CancellationToken ct,
        IDictionary<string, bool>? precheckedFeatures = null,
        IReadOnlyDictionary<string, DataExchangeEntityDescriptor>? prebuiltDescriptors = null
    )
    {
        var featureCache = precheckedFeatures is not null
            ? new Dictionary<string, bool>(precheckedFeatures, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        var providerDescriptors = new List<(
            IEntityDataExchangeProvider Provider,
            DataExchangeEntityDescriptor Descriptor
        )>(_providers.Count);
        var featureKeys = new List<string>();

        foreach (var provider in _providers.Values)
        {
            var desc =
                prebuiltDescriptors is not null
                && prebuiltDescriptors.TryGetValue(provider.EntityKey, out var existingDesc)
                    ? existingDesc
                    : await provider.GetDescriptorAsync(tenantId, ct);

            providerDescriptors.Add((provider, desc));
            if (!string.IsNullOrWhiteSpace(desc.ModuleImportFeatureKey))
            {
                featureKeys.Add(desc.ModuleImportFeatureKey);
            }

            if (!string.IsNullOrWhiteSpace(desc.RequiredFeatureKey))
            {
                featureKeys.Add(desc.RequiredFeatureKey);
            }
        }

        await ResolveFeatureFlagsBatchAsync(tenantId, featureKeys, featureCache, ct);

        bool IsCachedFeatureEnabled(string? key) =>
            string.IsNullOrWhiteSpace(key)
            || (featureCache.TryGetValue(key.Trim(), out var enabled) && enabled);

        var entries = new List<ProviderCatalogEntry>(providerDescriptors.Count);
        foreach (var (provider, desc) in providerDescriptors)
        {
            var moduleImportEnabled = IsCachedFeatureEnabled(desc.ModuleImportFeatureKey);
            var moduleRequiredEnabled = IsCachedFeatureEnabled(desc.RequiredFeatureKey);

            var canView = HasPerm(desc.RequiredViewPermission);
            var canExport =
                exportStudioEnabled
                && moduleRequiredEnabled
                && HasPerm(desc.RequiredExportPermission)
                && canView;
            var canImport =
                importStudioEnabled
                && moduleRequiredEnabled
                && moduleImportEnabled
                && desc.SupportedModes.Count > 0
                && HasPerm(desc.RequiredImportPermission)
                && (
                    HasPerm(desc.RequiredCreatePermission) || HasPerm(desc.RequiredUpdatePermission)
                );

            entries.Add(
                new ProviderCatalogEntry(
                    Provider: provider,
                    Descriptor: desc,
                    IsImportFeatureEnabled: importStudioEnabled
                        && moduleImportEnabled
                        && moduleRequiredEnabled,
                    IsExportFeatureEnabled: exportStudioEnabled && moduleRequiredEnabled,
                    CanImport: canImport,
                    CanExport: canExport
                )
            );
        }

        return entries;
    }

    private static IReadOnlyList<string> ComputeRelatedMultiSheetEntityKeys(
        string targetEntityKey,
        IReadOnlyDictionary<string, DataExchangeEntityDescriptor> descriptorsByKey,
        IReadOnlySet<string> accessibleEntityKeys
    )
    {
        if (!descriptorsByKey.ContainsKey(targetEntityKey) || descriptorsByKey.Count <= 1)
            return [];

        var clusterKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { targetEntityKey };
        var changed = true;
        while (changed)
        {
            changed = false;
            var activeQuotaResources = clusterKeys
                .Select(k =>
                    descriptorsByKey.TryGetValue(k, out var d) ? d.QuotaResourceType : null
                )
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var activeQuotaFeatures = clusterKeys
                .Select(k => descriptorsByKey.TryGetValue(k, out var d) ? d.QuotaFeatureKey : null)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var referencedParents = clusterKeys
                .SelectMany(k =>
                    descriptorsByKey.TryGetValue(k, out var d) ? d.ParentEntityKeys : []
                )
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var (key, desc) in descriptorsByKey)
            {
                if (clusterKeys.Contains(key))
                    continue;

                var isChildOfCluster = desc.ParentEntityKeys.Any(p => clusterKeys.Contains(p));
                var isParentOfCluster = referencedParents.Contains(key);
                var sharesQuotaResource =
                    !string.IsNullOrWhiteSpace(desc.QuotaResourceType)
                    && activeQuotaResources.Contains(desc.QuotaResourceType!);
                var sharesQuotaFeature =
                    !string.IsNullOrWhiteSpace(desc.QuotaFeatureKey)
                    && activeQuotaFeatures.Contains(desc.QuotaFeatureKey!);

                if (
                    isChildOfCluster
                    || isParentOfCluster
                    || sharesQuotaResource
                    || sharesQuotaFeature
                )
                {
                    clusterKeys.Add(key);
                    changed = true;
                }
            }
        }

        var accessibleCluster = clusterKeys
            .Where(accessibleEntityKeys.Contains)
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (accessibleCluster.Count <= 1)
            return [];

        var sortResult = DataExchangeMappingHelper.TryTopologicalSortSheets(
            accessibleCluster,
            k => k,
            descriptorsByKey
        );
        return sortResult.IsSuccess ? sortResult.Value : accessibleCluster;
    }
}
