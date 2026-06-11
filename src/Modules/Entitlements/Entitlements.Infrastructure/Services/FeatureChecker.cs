
using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Real implementation of IFeatureChecker, backed by the Entitlements module data.
///
/// Resolution chain for a feature value:
///   1. TenantFeatureOverride (per-tenant custom deal)  → found? return
///   2. EditionFeature (from tenant's active subscription) → found? return
///   3. Feature.DefaultValue (global fallback)           → return
///
/// All resolved values are cached in FeatureCache (per tenant).
/// </summary>
public sealed class FeatureChecker : IFeatureChecker
{
    private readonly FeatureCache _cache;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<FeatureChecker> _logger;

    public FeatureChecker(
        FeatureCache cache,
        IServiceProvider serviceProvider,
        ILogger<FeatureChecker> logger
    )
    {
        _cache = cache;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<bool> IsEnabledAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct = default
    )
    {
        var value = await ResolveValueAsync(tenantId, featureName, ct);
        return value != null && value.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<int> GetLimitAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct = default
    )
    {
        var value = await ResolveValueAsync(tenantId, featureName, ct);
        if (value != null && int.TryParse(value, out var limit))
            return limit;

        return -1; // unlimited by default
    }

    /// <inheritdoc />
    public async Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var subscriptionRepo =
                scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();

            var subscriptions = await subscriptionRepo.GetActiveForTenantAsync(tenantId, ct);
            if (subscriptions.Count == 0)
                return 0; // No subscription = free tier

            // Multi-subscription: take MAX TierLevel (highest tier wins)
            return subscriptions.Max(s => s.Edition.TierLevel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to resolve tier level for tenant {TenantId}", tenantId);
            return 0; // Fallback to free tier on error
        }
    }

    /// <summary>
    /// Resolve a single feature value for a tenant using the 3-level resolution chain.
    /// Uses cached values when available.
    /// </summary>
    private async Task<string?> ResolveValueAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct
    )
    {
        // 1. Check cache
        var cached = _cache.Get(tenantId);
        if (cached != null && cached.TryGetValue(featureName, out var cachedValue))
            return cachedValue;

        // 2. Cache miss — resolve all features for this tenant and cache them
        var resolved = await LoadAndCacheAllFeaturesAsync(tenantId, ct);
        return resolved.TryGetValue(featureName, out var resolvedValue) ? resolvedValue : null;
    }

    /// <summary>
    /// Load all feature values for a tenant from DB, applying the resolution chain,
    /// and cache the result.
    /// </summary>
    private async Task<Dictionary<string, string>> LoadAndCacheAllFeaturesAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        var resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var featureRepo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
            var overrideRepo =
                scope.ServiceProvider.GetRequiredService<IFeatureOverrideRepository>();
            var subscriptionRepo =
                scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();

            // Load all feature definitions (for defaults)
            var allFeatures = await featureRepo.GetAllAsync(ct);

            // Load tenant overrides
            var overrides = await overrideRepo.GetByTenantAsync(tenantId, ct);
            var overrideMap = overrides.ToDictionary(
                o => o.Feature.Name,
                o => o.Value,
                StringComparer.OrdinalIgnoreCase
            );

            // Load active subscriptions (for edition features)
            var subscriptions = await subscriptionRepo.GetActiveForTenantAsync(tenantId, ct);

            // Build merged edition features from all active subscriptions
            // Merge rule: Boolean = OR (true wins), Numeric = MAX, String = first subscription wins
            var editionFeatureMap = MergeSubscriptionFeatures(subscriptions);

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

            _cache.Set(tenantId, resolved);
            _logger.LogDebug(
                "Resolved {Count} features for tenant {TenantId} ({Overrides} overrides, {Subs} subscriptions)",
                resolved.Count,
                tenantId,
                overrides.Count,
                subscriptions.Count
            );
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
    /// Phase 1: only Base subscription exists, so this is a simple pass-through.
    /// Phase 2: applies merge rules (Boolean=OR, Numeric=MAX).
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
