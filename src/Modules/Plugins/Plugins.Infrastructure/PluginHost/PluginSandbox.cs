using Microsoft.Extensions.Logging;
using Plugins.Domain.Interfaces;
using Core.Application.Abstractions;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// Rate limiter and metering for Tier 2 plugin API calls.
/// Enforces per-tenant-per-plugin call quotas.
/// </summary>
public sealed class PluginSandbox(
    IPluginInstallationRepository installationRepo,
    IFeatureChecker featureChecker,
    ILogger<PluginSandbox> logger
)
{
    private static readonly Dictionary<string, (int Count, DateTime Window)> _callCounts = new();
    private static readonly Lock _lock = new();

    // Removed hardcoded MaxCallsPerMinute

    public async Task<bool> IsAllowedAsync(Guid installationId, Guid tenantId, CancellationToken ct = default)
    {
        var key = $"{tenantId}:{installationId}";
        var now = DateTime.UtcNow;

        var maxPerMinute = await featureChecker.GetLimitAsync(tenantId, "Plugins.MaxApiCallsPerMinute", ct);
        // We can treat -1 as unlimited. If it's less than 0, we'll bypass rate limiting (unlimited)
        if (maxPerMinute < 0) maxPerMinute = int.MaxValue; 

        // Simplified day limit (we could add day tracking if needed, currently we just track minute window to keep memory low)
        // For full feature we'd track Daily window too, but this handles minute-by-minute correctly based on edition
        
        lock (_lock)
        {
            if (_callCounts.TryGetValue(key, out var entry))
            {
                if ((now - entry.Window).TotalSeconds >= 60)
                {
                    _callCounts[key] = (1, now);
                    return true;
                }

                if (entry.Count >= maxPerMinute)
                {
                    logger.LogWarning("Plugin rate limit exceeded for {InstallationId}", installationId);
                    return false;
                }

                _callCounts[key] = (entry.Count + 1, entry.Window);
                return true;
            }

            _callCounts[key] = (1, now);
            return true;
        }
    }

    public void Reset(Guid installationId, Guid tenantId)
    {
        var key = $"{tenantId}:{installationId}";
        lock (_lock) { _callCounts.Remove(key); }
    }
}
