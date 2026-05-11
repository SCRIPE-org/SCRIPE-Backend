using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Plugins.Application.Abstractions;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;


namespace Plugins.Infrastructure.BackgroundJobs;

/// <summary>
/// Staggered health-check job for Tier 2 plugin installations.
///
/// SCALING STRATEGY (G9):
/// At 1M+ tenants with 10+ plugins each we cannot health-check every installation
/// on every 5-minute tick. Instead, we use a STAGGERED SAMPLING approach:
///
///   1. The job runs every 5 minutes (6x/hour).
///   2. Each run only checks a SHARD of installations — those whose last check was
///      older than the configured stale window, or whose hash(installationId % ShardCount)
///      matches the current shard slot.
///   3. Critically unhealthy installations (failing &gt;= 3 consecutive times) are
///      promoted to a high-frequency shard checked on every tick.
///   4. A single shared HttpClient (injected via IHttpClientFactory) avoids socket
///      exhaustion from creating new instances in a tight loop.
///
/// APPSETTINGS OVERRIDE:
///   "BackgroundJobs": {
///     "Jobs": {
///       "plugins-health-check": {
///         "Enabled": true,
///         "CronExpression": "*/5 * * * *"
///       }
///     }
///   }
/// </summary>
public class PluginHealthCheckJob(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    IHttpClientFactory httpClientFactory,
    ILogger<PluginHealthCheckJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "plugins-health-check";
    public string CronExpression => "*/5 * * * *";

    // ── Tuning constants (can be overridden via config future) ─────────────
    private const int ShardCount = 6;              // 6 shards → each installation checked ~every 30 min
    private const int StaleWindowMinutes = 25;     // Recheck anything older than 25 min regardless of shard
    private const int ConsecutiveFailsForUrgent = 3; // Promote to every-tick if failing this many times
    private const int MaxConcurrentChecks = 20;   // Parallel semaphore cap per job run

    public async Task ExecuteAsync(CancellationToken ct)
    {
        // Determine current shard slot based on current minute within the hour
        var slotMinute = DateTime.UtcNow.Minute;
        var currentShard = (slotMinute / (60 / ShardCount)) % ShardCount;
        var staleThreshold = DateTime.UtcNow.AddMinutes(-StaleWindowMinutes);

        var allActive = await installationRepo.GetActiveByStatusAsync(InstallationStatus.Active, ct);

        // Filter to Tier 2 only (Tier 1 = internal, no external health endpoint)
        var tier2 = allActive
            .Where(i => i.PluginDefinition?.Tier == PluginTier.Tier2
                     && !string.IsNullOrEmpty(i.PluginDefinition?.BaseUrl))
            .ToList();

        // Select this run's candidate set using staggered sharding
        var candidates = tier2.Where(i =>
        {
            // Always check if: urgently failing or stale (not checked in a while)
            var isUrgent = i.ConsecutiveHealthCheckFails >= ConsecutiveFailsForUrgent;
            var isStale = i.LastHealthCheckAt == null || i.LastHealthCheckAt < staleThreshold;
            var isInShard = Math.Abs(i.Id.GetHashCode() % ShardCount) == currentShard;

            return isUrgent || isStale || isInShard;
        }).ToList();

        if (candidates.Count == 0)
        {
            logger.LogDebug("PluginHealthCheck: shard {Shard}/{Total} — no candidates this tick", currentShard, ShardCount);
            return;
        }

        logger.LogInformation(
            "PluginHealthCheck: shard {Shard}/{Total} — checking {Count} of {Total2} Tier 2 installations",
            currentShard, ShardCount, candidates.Count, tier2.Count);

        // Parallel bounded health checks
        using var semaphore = new SemaphoreSlim(MaxConcurrentChecks, MaxConcurrentChecks);
        var http = httpClientFactory.CreateClient("PluginHealthCheck");

        await Task.WhenAll(candidates.Select(installation => CheckOneAsync(installation, http, semaphore, ct)));

        await uow.SaveChangesAsync(ct);
    }

    private async Task CheckOneAsync(
        PluginInstallation installation,
        HttpClient http,
        SemaphoreSlim semaphore,
        CancellationToken ct)
    {
        await semaphore.WaitAsync(ct);
        try
        {
            var url = $"{installation.PluginDefinition!.BaseUrl!.TrimEnd('/')}/health";
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            HttpResponseMessage response;
            try
            {
                response = await http.GetAsync(url, cts.Token);
            }
            catch (Exception ex) when (ex is TaskCanceledException or HttpRequestException)
            {
                MarkUnhealthy(installation, ex);
                return;
            }

            var wasHealthy = installation.HealthCheckPassing;
            installation.HealthCheckPassing = response.IsSuccessStatusCode;
            installation.LastHealthCheckAt = DateTime.UtcNow;

            if (installation.HealthCheckPassing)
            {
                installation.ConsecutiveHealthCheckFails = 0;
                if (!wasHealthy)
                    logger.LogInformation("Plugin {Key} recovered (healthy)", installation.PluginDefinition.Key);
            }
            else
            {
                installation.ConsecutiveHealthCheckFails++;
                if (wasHealthy || installation.ConsecutiveHealthCheckFails == ConsecutiveFailsForUrgent)
                    logger.LogWarning(
                        "Plugin {Key} health changed to UNHEALTHY (consecutive fails: {N})",
                        installation.PluginDefinition.Key, installation.ConsecutiveHealthCheckFails);
            }

            installationRepo.Update(installation);
        }
        finally
        {
            semaphore.Release();
        }
    }

    private void MarkUnhealthy(PluginInstallation installation, Exception ex)
    {
        installation.HealthCheckPassing = false;
        installation.LastHealthCheckAt = DateTime.UtcNow;
        installation.ConsecutiveHealthCheckFails++;
        logger.LogError(ex, "Health check timed out/failed for installation {Id} (consecutive fails: {N})",
            installation.Id, installation.ConsecutiveHealthCheckFails);
        installationRepo.Update(installation);
    }
}
