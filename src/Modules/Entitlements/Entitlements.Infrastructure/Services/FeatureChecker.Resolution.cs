using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Single-flight DB loading, invalidation-versioned caching, and subscription merge logic for
/// <see cref="FeatureChecker"/>.
/// </summary>
public sealed partial class FeatureChecker
{
    private async Task<Dictionary<string, string>> LoadFeaturesSingleFlightAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        var tenantLock = TenantLoadLocks.GetOrAdd(tenantId, _ => new SemaphoreSlim(1, 1));
        await tenantLock.WaitAsync(ct);
        try
        {
            var cached = _cache.Get(tenantId);
            if (cached != null)
                return cached;

            return await LoadAndCacheAllFeaturesAsync(tenantId, ct);
        }
        finally
        {
            tenantLock.Release();
        }
    }

    /// <summary>
    /// Load all feature values for a tenant from DB, applying the resolution chain,
    /// and cache the result unless invalidated mid-flight.
    /// </summary>
    private async Task<Dictionary<string, string>> LoadAndCacheAllFeaturesAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        var expectedVersion = _cache.CaptureVersion(tenantId);
        var resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var featureRepo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
            var overrideRepo =
                scope.ServiceProvider.GetRequiredService<IFeatureOverrideRepository>();
            var subscriptionRepo =
                scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var rlsElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();

            IReadOnlyList<Feature> allFeatures;
            IReadOnlyList<TenantFeatureOverride> overrides;
            List<TenantSubscription> subscriptions;

            // Elevate strictly around the explicit-tenantId DB reads so cold cache misses from
            // anonymous, platform, drill-down, or internal-service callers never read empty RLS
            // result sets and poison FeatureCache with default/disabled feature values.
            using (
                rlsElevation?.Begin(
                    RlsElevationReason.IdentityResolution,
                    "FeatureChecker.LoadAndCacheAllFeaturesAsync"
                )
            )
            {
                // Load all feature definitions (for defaults)
                allFeatures = await featureRepo.GetAllAsync(ct);

                // Load tenant overrides
                overrides = await overrideRepo.GetByTenantAsync(tenantId, ct);

                // Load active subscriptions ordered Base > Trial > AddOn for deterministic precedence
                subscriptions = (await subscriptionRepo.GetActiveForTenantAsync(tenantId, ct))
                    .OrderBy(s =>
                        s.Type == SubscriptionType.AddOn ? 2
                        : s.Type == SubscriptionType.Trial ? 1
                        : 0
                    )
                    .ThenBy(s => s.StartDate)
                    .ToList();
            }

            var overrideMap = overrides.ToDictionary(
                o => o.Feature.Name,
                o => o.Value,
                StringComparer.OrdinalIgnoreCase
            );

            // Build merged edition features from all active subscriptions and apply canonical pack defaults
            // Merge rule: Boolean = OR (true wins), Numeric = MAX, String = first subscription wins
            var editionFeatureMap = MergeSubscriptionFeatures(subscriptions);
            Core.Application.Common.FeaturePackExpansion.ApplyVenuePackDefaults(editionFeatureMap);

            // Apply resolution chain for each feature
            foreach (var feature in allFeatures)
            {
                if (feature.IsDeleted)
                    continue;

                // Marketing-only features are for display purposes only — never enforced.
                // Always return their DefaultValue so they cannot gate real functionality.
                if (feature.IsMarketingOnly)
                {
                    resolved[feature.Name] = feature.DefaultValue;
                    continue;
                }

                // Priority 1: Tenant override
                if (overrideMap.TryGetValue(feature.Name, out var overrideValue))
                {
                    resolved[feature.Name] = overrideValue;
                    continue;
                }

                // Priority 2: Edition feature (merged from all active subscriptions)
                if (editionFeatureMap.TryGetValue(feature.Name, out var editionValue))
                {
                    resolved[feature.Name] = editionValue;
                    continue;
                }

                // Priority 3: Feature default
                resolved[feature.Name] = feature.DefaultValue;
            }

            _cache.TrySetIfUnchanged(tenantId, resolved, expectedVersion);
            _logger.LogDebug(
                "Resolved {Count} features for tenant {TenantId} ({Overrides} overrides, {Subs} subscriptions)",
                resolved.Count,
                tenantId,
                overrides.Count,
                subscriptions.Count
            );
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to resolve features for tenant {TenantId}", tenantId);
            // On error, return empty — features will be re-resolved on next request
        }

        return resolved;
    }

    /// <summary>
    /// Merge features across multiple active subscriptions.
    /// Applies merge rules across subscriptions (Boolean=OR, Numeric=MAX).
    /// </summary>
    private static Dictionary<string, string> MergeSubscriptionFeatures(
        IReadOnlyList<TenantSubscription> subscriptions
    )
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sub in subscriptions)
        {
            foreach (var ef in sub.Edition.Features)
            {
                if (ef.IsDeleted || ef.Feature.IsDeleted)
                    continue;

                var featureName = ef.Feature.Name;
                var newValue = ef.Value;

                if (!merged.TryGetValue(featureName, out var existingValue))
                {
                    merged[featureName] = newValue;
                    continue;
                }

                // Merge rules
                merged[featureName] = ef.Feature.ValueType switch
                {
                    // Boolean: OR — true wins
                    FeatureValueType.Boolean => existingValue.Equals(
                        "true",
                        StringComparison.OrdinalIgnoreCase
                    ) || newValue.Equals("true", StringComparison.OrdinalIgnoreCase)
                        ? "true"
                        : "false",

                    // Numeric: MAX — higher wins, -1 (unlimited) beats everything
                    FeatureValueType.Numeric => MergeNumeric(existingValue, newValue),

                    // String: first subscription wins (Base > Trial > AddOn)
                    _ => existingValue,
                };
            }
        }

        return merged;
    }

    private static string MergeNumeric(string a, string b)
    {
        var aVal = int.TryParse(a, out var av) ? av : 0;
        var bVal = int.TryParse(b, out var bv) ? bv : 0;

        // -1 means unlimited — always wins
        if (aVal == -1 || bVal == -1)
            return "-1";

        return Math.Max(aVal, bVal).ToString();
    }
}
