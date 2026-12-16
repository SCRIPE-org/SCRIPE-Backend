using Core.Application.Abstractions;

namespace Core.Application.Caching;

/// <summary>
/// Shared monotonic generation-stamp helpers isolating cache-miss refills from concurrent
/// invalidations across Redis and MemoryCache providers without triggering <c>RemoveByPrefixAsync</c>
/// stamp erasure back to generation <c>0</c>.
/// </summary>
public static class CacheGenerationFence
{
    private static readonly TimeSpan DefaultGenerationTtl = TimeSpan.FromDays(1);

    /// <summary>
    /// Reads the current numeric generation stamp for <paramref name="generationKey"/>, returning
    /// <c>0</c> when uninitialized.
    /// </summary>
    public static async Task<long> ReadGenerationAsync(
        ICacheService? cache,
        string generationKey,
        CancellationToken ct = default
    )
    {
        if (cache is null || string.IsNullOrWhiteSpace(generationKey))
        {
            return 0L;
        }

        return await cache.GetLongAsync(generationKey, ct) ?? 0L;
    }

    /// <summary>
    /// Attempts to read the current numeric generation stamp while preserving caller cancellation.
    /// Returns <see langword="false"/> when cache storage fails so callers can bypass caching and
    /// read authoritative backing storage instead of masking outages.
    /// </summary>
    public static async Task<(bool Succeeded, long Generation)> TryReadGenerationAsync(
        ICacheService? cache,
        string generationKey,
        CancellationToken ct = default
    )
    {
        if (cache is null || string.IsNullOrWhiteSpace(generationKey))
        {
            return (false, 0L);
        }

        try
        {
            var value = await cache.GetLongAsync(generationKey, ct) ?? 0L;
            return (true, value);
        }
        catch (Exception ex)
            when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return (false, 0L);
        }
    }

    /// <summary>
    /// Atomically advances <paramref name="generationKey"/> past its observed value so any
    /// in-flight cache refill started before invalidation writes only to a superseded key version.
    /// </summary>
    public static async Task<long> BumpGenerationAsync(
        ICacheService? cache,
        string generationKey,
        TimeSpan? ttl = null,
        CancellationToken ct = default
    )
    {
        if (cache is null || string.IsNullOrWhiteSpace(generationKey))
        {
            return 0L;
        }

        var current = await cache.GetLongAsync(generationKey, ct) ?? 0L;
        // Keep values within IEEE-754 53-bit integer precision (~9e15) for Redis Lua tonumber() safety.
        var candidate = Math.Max(current + 1L, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return await cache.SetMaxAsync(generationKey, candidate, ttl ?? DefaultGenerationTtl, ct);
    }

    /// <summary>
    /// Builds the generation key protecting tenant-entitlement role-graph loads outside the
    /// <c>Permissions:</c> prefix so prefix clears cannot reset the monotonic fence to <c>0</c>.
    /// </summary>
    public static string BuildTenantEntitlementsGenerationKey(Guid tenantId) =>
        TenantCacheScope.BuildScopedPrefix(tenantId, $"PermissionsGen:{tenantId:N}");

    /// <summary>
    /// Builds the generation key protecting individual tenant-settings security-policy node loads
    /// outside the <c>TenantSettings:</c> prefix so prefix clears cannot reset the monotonic fence to <c>0</c>.
    /// </summary>
    public static string BuildTenantSettingsGenerationKey(Guid tenantId) =>
        TenantCacheScope.BuildScopedPrefix(tenantId, $"TenantSettingsGen:{tenantId:N}");

    /// <summary>
    /// Advances the generation fence protecting tenant-scoped <c>TenantSettings:</c> or
    /// <c>Permissions:</c> prefix invalidations so concurrent reads cannot restore stale values.
    /// </summary>
    public static Task BumpGenerationForPrefixAsync(
        ICacheService? cache,
        Guid tenantId,
        string prefix,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || string.IsNullOrEmpty(prefix))
        {
            return Task.CompletedTask;
        }

        if (prefix.StartsWith("TenantSettings:", StringComparison.OrdinalIgnoreCase))
        {
            return BumpGenerationAsync(cache, BuildTenantSettingsGenerationKey(tenantId), ct: ct);
        }

        if (prefix.StartsWith("Permissions:", StringComparison.OrdinalIgnoreCase))
        {
            return BumpGenerationAsync(
                cache,
                BuildTenantEntitlementsGenerationKey(tenantId),
                ct: ct
            );
        }

        return Task.CompletedTask;
    }
}
