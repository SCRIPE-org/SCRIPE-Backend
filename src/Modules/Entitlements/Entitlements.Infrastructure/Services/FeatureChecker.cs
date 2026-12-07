using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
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
public sealed partial class FeatureChecker : IFeatureChecker
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> TenantLoadLocks = new();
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
    public async Task<IReadOnlySet<string>> GetEnabledFlagsAsync(
        Guid tenantId,
        IReadOnlyCollection<string> featureNames,
        CancellationToken ct = default
    )
    {
        if (featureNames.Count == 0)
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var resolved = _cache.Get(tenantId) ?? await LoadFeaturesSingleFlightAsync(tenantId, ct);
        var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var featureName in featureNames)
        {
            if (
                !string.IsNullOrWhiteSpace(featureName)
                && resolved.TryGetValue(featureName, out var value)
                && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
            )
            {
                enabled.Add(featureName);
            }
        }

        return enabled;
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
            var rlsElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();

            // Explicit tenantId lookup: elevate strictly for this read so anonymous, platform,
            // internal microservice, or drill-down callers never observe empty RLS results.
            using var rlsScope = rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "FeatureChecker.GetTenantTierLevelAsync"
            );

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
    /// Uses cached values when available (including negative cache hits for unknown flags).
    /// </summary>
    private async Task<string?> ResolveValueAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct
    )
    {
        // 1. Check cache — once cached for a tenant, missing keys are negative-cache hits.
        var cached = _cache.Get(tenantId);
        if (cached != null)
            return cached.TryGetValue(featureName, out var cachedValue) ? cachedValue : null;

        // 2. Cache miss — single-flight load all features for this tenant and cache them
        var resolved = await LoadFeaturesSingleFlightAsync(tenantId, ct);
        return resolved.TryGetValue(featureName, out var resolvedValue) ? resolvedValue : null;
    }
}
