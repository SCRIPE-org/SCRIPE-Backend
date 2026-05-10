using Microsoft.Extensions.Logging;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// Rate limiter and metering for Tier 2 plugin API calls.
/// Enforces per-tenant-per-plugin call quotas.
/// </summary>
public sealed class PluginSandbox(
    IPluginInstallationRepository installationRepo,
    ILogger<PluginSandbox> logger
)
{
    private static readonly Dictionary<string, (int Count, DateTime Window)> _callCounts = new();
    private static readonly Lock _lock = new();

    private const int MaxCallsPerMinute = 60;

    public bool IsAllowed(Guid installationId, Guid tenantId)
    {
        var key = $"{tenantId}:{installationId}";
        var now = DateTime.UtcNow;

        lock (_lock)
        {
            if (_callCounts.TryGetValue(key, out var entry))
            {
                if ((now - entry.Window).TotalSeconds >= 60)
                {
                    _callCounts[key] = (1, now);
                    return true;
                }

                if (entry.Count >= MaxCallsPerMinute)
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
