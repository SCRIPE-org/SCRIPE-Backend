using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// Rate limiter and metering boundary for Tier 2 plugin API calls.
/// Enforces per-tenant-per-plugin call quotas using Redis-backed distributed counters.
/// This is not an execution sandbox: Tier 2 plugins run outside SCRIPE and are
/// reached through Tier2PluginGateway. Keep process/network isolation claims out
/// of product and security documentation unless a real isolation layer is added.
///
/// G9 Fix: Replaced static in-process Dictionary (incompatible with horizontal scaling)
/// with <see cref="ICacheService"/> (Redis) so rate limits are shared across all app instances.
/// </summary>
public sealed class PluginSandbox(
    IPluginInstallationRepository installationRepo,
    IFeatureChecker featureChecker,
    ICacheService cacheService,
    ILogger<PluginSandbox> logger
)
{
    private readonly IPluginInstallationRepository _installationRepo = installationRepo;

    /// <summary>Internal rate-limit tracking entry stored in Redis.</summary>
    private sealed record RateLimitEntry(int Count, DateTime WindowStart);

    public async Task<bool> IsAllowedAsync(
        Guid installationId,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var maxPerMinute = await featureChecker.GetLimitAsync(
            tenantId,
            "Plugins.MaxApiCallsPerMinute",
            ct
        );
        // -1 means unlimited
        if (maxPerMinute < 0)
            return true;

        // 0 means unavailable. The window-based check below only fires when a cache entry
        // already exists, so without this the very first call in every fresh ~60s window
        // would slip through unconditionally regardless of the configured limit.
        if (maxPerMinute == 0)
            return false;

        var cacheKey = $"plugin-ratelimit:{tenantId}:{installationId}";
        var now = DateTime.UtcNow;

        var entry = await cacheService.GetAsync<RateLimitEntry>(cacheKey, ct);

        if (entry is not null && (now - entry.WindowStart).TotalSeconds < 60)
        {
            if (entry.Count >= maxPerMinute)
            {
                logger.LogWarning(
                    "Plugin rate limit exceeded for installation {InstallationId} (tenant {TenantId}). "
                        + "Count={Count}/{Max}",
                    installationId,
                    tenantId,
                    entry.Count,
                    maxPerMinute
                );
                return false;
            }

            await cacheService.SetAsync(
                cacheKey,
                entry with
                {
                    Count = entry.Count + 1,
                },
                TimeSpan.FromSeconds(60),
                ct
            );
            return true;
        }

        // First call in this window — start a new entry with 60s TTL
        await cacheService.SetAsync(
            cacheKey,
            new RateLimitEntry(1, now),
            TimeSpan.FromSeconds(60),
            ct
        );

        return true;
    }

    /// <summary>
    /// Resets the rate limit counter for a specific installation (e.g. after uninstall or testing).
    /// </summary>
    public async Task ResetAsync(Guid installationId, Guid tenantId, CancellationToken ct = default)
    {
        var cacheKey = $"plugin-ratelimit:{tenantId}:{installationId}";
        await cacheService.RemoveAsync(cacheKey, ct);
        logger.LogInformation("Rate limit reset for installation {InstallationId}", installationId);
    }

    /// <summary>
    /// Synchronous reset kept for backwards compatibility but delegates to async.
    /// </summary>
    public void Reset(Guid installationId, Guid tenantId) =>
        ResetAsync(installationId, tenantId).GetAwaiter().GetResult();
}
