using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Read-only quota telemetry and batched feature-flag helpers for <see cref="DataExchangeOrchestrator"/> GET paths.
/// Guarantees zero DB writes during catalog discovery and deduplicates shared usage counts.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    private async Task ResolveFeatureFlagsBatchAsync(
        Guid tenantId,
        IReadOnlyCollection<string> featureKeys,
        IDictionary<string, bool> featureCache,
        CancellationToken ct
    )
    {
        var missing = featureKeys
            .Where(static k => !string.IsNullOrWhiteSpace(k))
            .Select(static k => k.Trim())
            .Where(k => !featureCache.ContainsKey(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (missing.Length == 0)
        {
            return;
        }

        if (tenantId == Guid.Empty && _currentUser.IsSystemProtectedAdmin)
        {
            foreach (var key in missing)
            {
                featureCache[key] = true;
            }
            return;
        }

        var enabledFlags = await _featureChecker.GetEnabledFlagsAsync(tenantId, missing, ct);
        if (enabledFlags is ISet<string>)
        {
            foreach (var key in missing)
            {
                featureCache[key] = enabledFlags.Contains(key);
            }
            return;
        }

        // Fallback for unit-test mocks that only stubbed IsEnabledAsync.
        foreach (var key in missing)
        {
            featureCache[key] = await IsFeatureEnabledAsync(tenantId, key, ct);
        }
    }

    private async Task<(
        bool IsEnforced,
        int Used,
        int Reserved,
        int MaxLimit,
        int RemainingSlots
    )> GetReadOnlyQuotaSnapshotAsync(
        Guid tenantId,
        DataExchangeEntityDescriptor desc,
        IEntityDataExchangeProvider provider,
        IReadOnlyDictionary<string, QuotaStatusSnapshot>? preloadedQuotas,
        IDictionary<string, int> featureLimitCache,
        IDictionary<string, int> liveUsageCache,
        CancellationToken ct
    )
    {
        var enforced = false;
        var used = 0;
        var reserved = 0;
        var maxLimit = -1;
        var remaining = int.MaxValue;
        var quotaLookupFailed = false;
        int? poolMaxLimit = null;
        int? poolRemaining = null;

        if (!string.IsNullOrWhiteSpace(desc.QuotaResourceType))
        {
            try
            {
                var snap =
                    preloadedQuotas is IDictionary<string, QuotaStatusSnapshot>
                        ? (
                            preloadedQuotas.TryGetValue(desc.QuotaResourceType, out var preloaded)
                                ? preloaded
                                : new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue)
                        )
                        : await _quotaCounter.GetQuotaStatusAsync(
                            tenantId,
                            desc.QuotaResourceType,
                            ct
                        );

                if (snap?.IsLookupFailure == true)
                {
                    quotaLookupFailed = true;
                    enforced = true;
                    used = 0;
                    reserved = 0;
                    maxLimit = 0;
                    remaining = 0;
                }
                else if (snap is not null)
                {
                    reserved = snap.Reserved;
                    if (
                        snap.PoolMax is int poolMax
                        && poolMax >= 0
                        && snap.PoolUsage is int poolUsage
                    )
                    {
                        poolMaxLimit = poolMax;
                        poolRemaining = Math.Max(0, poolMax - poolUsage);
                    }

                    if (snap.IsEnforced && snap.MaxLimit >= 0)
                    {
                        enforced = true;
                        used = snap.Used;
                        maxLimit = snap.MaxLimit;
                        remaining = snap.RemainingSlots;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                quotaLookupFailed = true;
                enforced = true;
                used = 0;
                reserved = 0;
                maxLimit = 0;
                remaining = 0;
                _logger.LogWarning(
                    ex,
                    "Failed to load persisted quota counter status for tenant {TenantId}, quota {QuotaResourceType}.",
                    tenantId,
                    desc.QuotaResourceType
                );
            }
        }

        if (!quotaLookupFailed && !string.IsNullOrWhiteSpace(desc.QuotaFeatureKey))
        {
            try
            {
                if (!featureLimitCache.TryGetValue(desc.QuotaFeatureKey, out var featureLimit))
                {
                    featureLimit = await _featureChecker.GetLimitAsync(
                        tenantId,
                        desc.QuotaFeatureKey,
                        ct
                    );
                    featureLimitCache[desc.QuotaFeatureKey] = featureLimit;
                }

                if (featureLimit >= 0)
                {
                    var usageCacheKey = !string.IsNullOrWhiteSpace(desc.QuotaResourceType)
                        ? desc.QuotaResourceType
                        : desc.QuotaFeatureKey;

                    if (!liveUsageCache.TryGetValue(usageCacheKey, out var liveUsed))
                    {
                        using (BeginTenantScopedRls("DataExchangeOrchestrator.GetUsageCount"))
                        {
                            liveUsed = Math.Max(
                                0,
                                await provider.GetCurrentUsageCountAsync(tenantId, ct)
                            );
                        }

                        liveUsageCache[usageCacheKey] = liveUsed;
                    }

                    // Apply the live feature limit authoritatively without capping at a stale
                    // persisted QuotaCounter.Max, while factoring in active reservations and pool limits.
                    var effectiveUsed =
                        reserved > 0 ? Math.Max(liveUsed, used + reserved) : liveUsed;
                    var featureRemaining = Math.Max(0, featureLimit - effectiveUsed);
                    enforced = true;
                    used = liveUsed;
                    maxLimit = featureLimit;
                    remaining = poolRemaining.HasValue
                        ? Math.Min(featureRemaining, poolRemaining.Value)
                        : featureRemaining;
                }
                else if (featureLimit < 0)
                {
                    // Unlimited live feature limit (-1): clear stale finite persisted counter
                    // caps without writing on GET, retaining only explicit pool limits if present.
                    if (poolRemaining.HasValue && poolMaxLimit.HasValue)
                    {
                        enforced = true;
                        maxLimit = poolMaxLimit.Value;
                        remaining = poolRemaining.Value;
                    }
                    else
                    {
                        enforced = false;
                        used = 0;
                        reserved = 0;
                        maxLimit = -1;
                        remaining = -1;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to query live quota telemetry for tenant {TenantId}, entity {EntityKey}.",
                    tenantId,
                    desc.EntityKey
                );
            }
        }

        return (enforced, used, reserved, maxLimit, enforced ? remaining : -1);
    }
}
