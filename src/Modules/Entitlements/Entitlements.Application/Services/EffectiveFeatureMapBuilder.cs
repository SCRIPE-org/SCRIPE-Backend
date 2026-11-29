using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Builds and merges effective tenant feature maps across active edition subscriptions,
/// feature defaults, and active non-deleted <see cref="TenantFeatureOverride"/> records.
/// </summary>
public static partial class EffectiveFeatureMapBuilder
{
    /// <summary>
    /// Builds an effective feature dictionary from a single edition layered with active non-deleted overrides.
    /// </summary>
    public static Dictionary<string, string> Build(
        Edition? edition,
        IReadOnlyList<TenantFeatureOverride>? overrides = null,
        IReadOnlyDictionary<Guid, string>? featureNamesById = null,
        Guid? excludeOverrideFeatureId = null,
        IReadOnlyList<Feature>? allFeatures = null
    )
    {
        return BuildFromEditions(
            edition is null ? [] : [edition],
            overrides,
            featureNamesById,
            excludeOverrideFeatureId,
            allFeatures
        );
    }

    /// <summary>
    /// Builds an effective feature dictionary across one or more active editions layered with
    /// active non-deleted tenant overrides.
    /// </summary>
    public static Dictionary<string, string> BuildFromEditions(
        IEnumerable<Edition?> editions,
        IReadOnlyList<TenantFeatureOverride>? overrides = null,
        IReadOnlyDictionary<Guid, string>? featureNamesById = null,
        Guid? excludeOverrideFeatureId = null,
        IReadOnlyList<Feature>? allFeatures = null
    )
    {
        var effective = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var typeByName = new Dictionary<string, FeatureValueType>(StringComparer.OrdinalIgnoreCase);
        var marketingDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (allFeatures is not null)
        {
            foreach (var feature in allFeatures)
            {
                if (feature.IsDeleted || string.IsNullOrEmpty(feature.Name))
                    continue;

                effective[feature.Name] = feature.DefaultValue;
                typeByName[feature.Name] = feature.ValueType;
                if (feature.IsMarketingOnly)
                    marketingDefaults[feature.Name] = feature.DefaultValue;
            }
        }

        // Merge edition features first so defaults from allFeatures never skew Numeric/Boolean merges.
        var editionMerged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var edition in editions)
        {
            if (edition?.Features is null)
                continue;

            foreach (var ef in edition.Features)
            {
                if (ef.IsDeleted || ef.Feature?.IsDeleted == true)
                    continue;

                var name = ResolveFeatureName(ef.Feature?.Name, ef.FeatureId, featureNamesById);
                if (string.IsNullOrEmpty(name))
                    continue;

                if (ef.Feature is { IsMarketingOnly: true } loadedFeature)
                    marketingDefaults.TryAdd(name, loadedFeature.DefaultValue);

                var valueType =
                    ef.Feature?.ValueType
                    ?? typeByName.GetValueOrDefault(name, FeatureValueType.Text);
                typeByName[name] = valueType;

                if (!editionMerged.TryGetValue(name, out var existing))
                {
                    editionMerged[name] = ef.Value;
                    continue;
                }

                editionMerged[name] = MergeEditionFeatureValue(existing, ef.Value, valueType);
            }
        }

        // Apply canonical product-pack defaults with TryAdd AFTER edition merge and BEFORE
        // layering TenantFeatureOverride values so explicit overrides always win.
        FeaturePackExpansion.ApplyVenuePackDefaults(editionMerged);

        foreach (var (name, value) in editionMerged)
            effective[name] = value;

        if (overrides is not null)
        {
            foreach (var ovr in overrides)
            {
                if (ovr.IsDeleted || !ovr.IsActive)
                    continue;

                if (
                    excludeOverrideFeatureId.HasValue
                    && ovr.FeatureId == excludeOverrideFeatureId.Value
                )
                    continue;

                var name = ResolveFeatureName(ovr.Feature?.Name, ovr.FeatureId, featureNamesById);
                if (string.IsNullOrEmpty(name))
                    continue;

                effective[name] = ovr.Value;
            }
        }

        // Enforce IsMarketingOnly LAST so neither EditionFeature nor TenantFeatureOverride
        // can turn a display-only feature into an enforced gate.
        foreach (var (name, defaultValue) in marketingDefaults)
            effective[name] = defaultValue;

        return effective;
    }

    /// <summary>
    /// Recomputes merged effective features (active subscription edition(s) + active non-deleted overrides)
    /// and re-provisions <c>QuotaCounter</c> limits for the tenant.
    /// </summary>
    public static async Task SyncNumericQuotaCountersAsync(
        Guid tenantId,
        ISubscriptionRepository subscriptionRepo,
        IFeatureOverrideRepository overrideRepo,
        IQuotaCounterProvisioner? quotaProvisioner,
        IEditionRepository? editionRepo = null,
        ITenantHierarchyService? hierarchyService = null,
        IReadOnlyDictionary<Guid, string>? fallbackFeatureNames = null,
        KeyValuePair<string, string>? appliedOverride = null,
        Guid? excludeOverrideFeatureId = null,
        IReadOnlyList<Feature>? allFeatures = null,
        CancellationToken ct = default
    )
    {
        if (quotaProvisioner is null)
            return;

        var subscriptions = await ResolveActiveSubscriptionsAsync(tenantId, subscriptionRepo, ct);
        if (subscriptions.Count == 0)
            return;

        var editions = new List<Edition>(subscriptions.Count);
        foreach (var sub in subscriptions)
        {
            var edition = sub.Edition;
            if ((edition is null || edition.Features.Count == 0) && editionRepo is not null)
                edition = await editionRepo.GetWithFeaturesAsync(sub.EditionId, ct);

            if (edition is not null)
                editions.Add(edition);
        }

        if (editions.Count == 0)
            return;

        var overrides = await overrideRepo.GetByTenantAsync(tenantId, ct);
        var effectiveFeatures = BuildFromEditions(
            editions,
            overrides,
            fallbackFeatureNames,
            excludeOverrideFeatureId,
            allFeatures
        );

        if (appliedOverride is { Key: var key, Value: var val } && !string.IsNullOrEmpty(key))
            effectiveFeatures[key] = val;

        var parentTenantId = hierarchyService is not null
            ? await hierarchyService.GetParentTenantIdAsync(tenantId, ct)
            : null;

        await quotaProvisioner.ProvisionAsync(tenantId, effectiveFeatures, parentTenantId, ct);
    }

    private static async Task<IReadOnlyList<TenantSubscription>> ResolveActiveSubscriptionsAsync(
        Guid tenantId,
        ISubscriptionRepository subscriptionRepo,
        CancellationToken ct
    )
    {
        var activeSubscriptions = await subscriptionRepo.GetActiveForTenantAsync(tenantId, ct);
        if (activeSubscriptions is { Count: > 0 })
            return activeSubscriptions;

        var activeBase = await subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        return activeBase is null ? [] : [activeBase];
    }

    private static string? ResolveFeatureName(
        string? navigationName,
        Guid featureId,
        IReadOnlyDictionary<Guid, string>? featureNamesById
    )
    {
        if (!string.IsNullOrEmpty(navigationName))
            return navigationName;

        return featureNamesById is not null && featureNamesById.TryGetValue(featureId, out var name)
            ? name
            : null;
    }

    private static string MergeEditionFeatureValue(
        string existing,
        string incoming,
        FeatureValueType valueType
    ) =>
        valueType switch
        {
            FeatureValueType.Boolean => existing.Equals("true", StringComparison.OrdinalIgnoreCase)
            || incoming.Equals("true", StringComparison.OrdinalIgnoreCase)
                ? "true"
                : "false",
            FeatureValueType.Numeric => MergeNumeric(existing, incoming),
            _ => existing,
        };

    private static string MergeNumeric(string a, string b)
    {
        var aVal = int.TryParse(a, out var av) ? av : 0;
        var bVal = int.TryParse(b, out var bv) ? bv : 0;
        if (aVal == -1 || bVal == -1)
            return "-1";
        return Math.Max(aVal, bVal).ToString();
    }
}
