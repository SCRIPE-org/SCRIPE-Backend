using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plugins.Application.Abstractions;
using Plugins.Domain.Entities;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.BackgroundJobs;

/// <summary>
/// Resilient, sharded health-check job for Tier 2 plugin installations.
///
/// ENTERPRISE RESILIENCE &amp; SCALING (G9):
///   1. Staggered Sharding: Partitions active Tier 2 installations across 6 hourly slots (~every 30 min).
///   2. Circuit Breaker &amp; Exponential Backoff:
///      - Healthy (0 fails): Checked on normal sharded cadence or 25m stale threshold.
///      - Transient failure (1-2 fails): Quick re-check after 5m / 10m to confirm blip.
///      - Circuit Tripped (&gt;= 3 fails): Transitions to OPEN. Backs off progressively (30m -&gt; 2h -&gt; 6h -&gt; 24h).
///        Prevents positive-feedback failure storms and log pollution against dead/offline downstream hosts.
///      - Half-Open Trial Probe: Once backoff elapses, a single probe is evaluated. On success, circuit CLOSES
///        and recovers cleanly. On failure, backoff escalates.
///   3. Thread-Safe Concurrency:
///      Decouples parallel HTTP I/O (bounded by SemaphoreSlim) from EF Core DbContext updates. All DbContext
///      mutations and unit-of-work commits occur sequentially on the main job thread, eliminating
///      concurrency conflicts.
///   4. Telemetry Sanitation:
///      External network/DNS timeouts are treated as operational health transitions, logging structured warnings
///      without dumping 25-line SocketException stack traces to console/Sentry.
///   5. Development Mock Support:
///      Configurable synthetic probe responses for dev mock domains (*.scripe.io, *.example, localhost)
///      via PluginHealthCheckOptions.SimulateDevMocks.
/// </summary>
public class PluginHealthCheckJob(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    IHttpClientFactory httpClientFactory,
    ILogger<PluginHealthCheckJob> logger,
    IOptions<PluginHealthCheckOptions>? options = null,
    IRlsElevationScope? rlsElevation = null
) : IAutoRegisteredJob
{
    public string JobId => "plugins-health-check";
    public string CronExpression => "*/5 * * * *";

    private readonly PluginHealthCheckOptions _options =
        options?.Value ?? new PluginHealthCheckOptions();

    public async Task ExecuteAsync(CancellationToken ct)
    {
        if (!_options.Enabled)
        {
            logger.LogDebug("PluginHealthCheck: Job is disabled via configuration");
            return;
        }

        var utcNow = DateTime.UtcNow;
        var slotMinute = utcNow.Minute;
        var shardCount = Math.Max(1, _options.ShardCount);
        var currentShard = (slotMinute / (60 / shardCount)) % shardCount;

        // DB-level filter — loads only Active Tier 2 installations with a BaseUrl configured.
        // Elevate strictly around database I/O so outbound HTTP probes run unelevated.
        List<PluginInstallation> tier2;
        using (
            var readScope =
                rlsElevation?.Begin(
                    RlsElevationReason.BackgroundJob,
                    "PluginHealthCheckJob.LoadTier2Installations"
                )
                ?? RlsElevationScope.BeginAmbient(
                    RlsElevationReason.BackgroundJob,
                    "PluginHealthCheckJob.LoadTier2Installations",
                    logger
                )
        )
        {
            tier2 = await installationRepo.GetActiveTier2ForHealthCheckAsync(ct);
        }

        // Select candidates due for health check (respecting shard and circuit breaker backoff)
        var candidates = tier2
            .Where(i =>
                IsDueForCheck(i, utcNow, currentShard, shardCount, _options.StaleWindowMinutes)
            )
            .ToList();

        if (candidates.Count == 0)
        {
            logger.LogDebug(
                "PluginHealthCheck: shard {Shard}/{Total} — no candidates due this tick ({TotalTier2} total installations in catalog)",
                currentShard,
                shardCount,
                tier2.Count
            );
            return;
        }

        logger.LogInformation(
            "PluginHealthCheck: shard {Shard}/{Total} — probing {Count} of {Total2} Tier 2 installations",
            currentShard,
            shardCount,
            candidates.Count,
            tier2.Count
        );

        var maxConcurrency = Math.Max(1, _options.MaxConcurrentChecks);
        using var semaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency);
        var http = httpClientFactory.CreateClient("PluginHealthCheck");

        // Step 1: Run HTTP I/O probes concurrently (decoupled from DbContext to guarantee thread safety)
        var probeTasks = candidates
            .Select(inst => ProbeOneAsync(inst, http, semaphore, ct))
            .ToArray();
        var probeResults = await Task.WhenAll(probeTasks);

        // Step 2: Apply updates sequentially to DbContext (100% thread safe) under BackgroundJob elevation
        using var writeScope =
            rlsElevation?.Begin(
                RlsElevationReason.BackgroundJob,
                "PluginHealthCheckJob.PersistProbeResults"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "PluginHealthCheckJob.PersistProbeResults",
                logger
            );
        var updatedCount = 0;
        foreach (var result in probeResults)
        {
            ApplyProbeResult(result, utcNow);
            updatedCount++;
        }

        if (updatedCount > 0)
        {
            await uow.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Calculates the exponential backoff duration based on consecutive failures.
    /// Prevents positive-feedback failure storms against dead or unreachable downstream services.
    /// </summary>
    public static TimeSpan GetBackoffDuration(int consecutiveFails)
    {
        return consecutiveFails switch
        {
            <= 0 => TimeSpan.Zero,
            1 => TimeSpan.FromMinutes(5), // Transient blip: re-verify on next 5-min tick
            2 => TimeSpan.FromMinutes(10), // Quick confirmation retry before circuit trips
            >= 3 and <= 5 => TimeSpan.FromMinutes(30), // Circuit OPEN: backoff 30 minutes
            >= 6 and <= 10 => TimeSpan.FromHours(2), // Circuit OPEN: backoff 2 hours
            >= 11 and <= 20 => TimeSpan.FromHours(6), // Circuit OPEN: backoff 6 hours
            _ => TimeSpan.FromHours(24), // Dead host / quarantined: backoff 24 hours
        };
    }

    /// <summary>
    /// Evaluates whether an installation is eligible for a health check probe this tick.
    /// </summary>
    public static bool IsDueForCheck(
        PluginInstallation installation,
        DateTime utcNow,
        int currentShard,
        int shardCount,
        int staleWindowMinutes
    )
    {
        if (installation.LastHealthCheckAt == null)
            return true; // Never checked before

        var elapsed = utcNow - installation.LastHealthCheckAt.Value;

        if (installation.ConsecutiveHealthCheckFails == 0)
        {
            // Normal sharded sampling for healthy services
            var isStale = elapsed >= TimeSpan.FromMinutes(staleWindowMinutes);
            var isInShard = Math.Abs(installation.Id.GetHashCode() % shardCount) == currentShard;
            return isStale || isInShard;
        }

        // Circuit Breaker exponential backoff
        var requiredBackoff = GetBackoffDuration(installation.ConsecutiveHealthCheckFails);
        return elapsed >= requiredBackoff;
    }

    public record ProbeResult(
        PluginInstallation Installation,
        bool IsSuccess,
        string? ErrorReason,
        int? StatusCode,
        bool IsSimulated
    );

    private async Task<ProbeResult> ProbeOneAsync(
        PluginInstallation installation,
        HttpClient http,
        SemaphoreSlim semaphore,
        CancellationToken ct
    )
    {
        await semaphore.WaitAsync(ct);
        try
        {
            var rawBaseUrl = installation.PluginDefinition?.BaseUrl;
            if (string.IsNullOrWhiteSpace(rawBaseUrl))
            {
                return new ProbeResult(
                    installation,
                    false,
                    "BaseUrl is null or empty",
                    null,
                    false
                );
            }

            var url = $"{rawBaseUrl.TrimEnd('/')}/health";

            // Dev mock simulation check:
            if (_options.SimulateDevMocks && IsMockHost(rawBaseUrl))
            {
                logger.LogDebug(
                    "PluginHealthCheck: Simulated healthy probe for mock development endpoint {Url}",
                    url
                );
                return new ProbeResult(installation, true, null, 200, true);
            }

            if (!Core.Application.Features.Webhooks.WebhookUrlPolicy.IsStructurallyValid(url))
            {
                return new ProbeResult(
                    installation,
                    false,
                    "Blocked non-HTTPS or disallowed plugin health-check URL.",
                    null,
                    false
                );
            }

            var timeoutSeconds = Math.Max(1, _options.TimeoutSeconds);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            try
            {
                var response = await http.GetAsync(url, cts.Token);
                var isOk = response.IsSuccessStatusCode;
                var statusCode = (int)response.StatusCode;
                var reason = isOk ? null : $"HTTP {statusCode} {response.ReasonPhrase}".Trim();

                return new ProbeResult(installation, isOk, reason, statusCode, false);
            }
            catch (Exception ex) when (ex is TaskCanceledException or HttpRequestException)
            {
                var cleanReason = ExtractCleanReason(ex, timeoutSeconds);
                return new ProbeResult(installation, false, cleanReason, null, false);
            }
            catch (Exception ex)
            {
                var cleanReason = $"Unexpected error: {ex.Message}";
                return new ProbeResult(installation, false, cleanReason, null, false);
            }
        }
        finally
        {
            semaphore.Release();
        }
    }

    private static bool IsMockHost(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
            return false;

        var host = uri.Host;
        return host.EndsWith(".scripe.io", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".example", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".test", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractCleanReason(Exception ex, int timeoutSeconds)
    {
        if (ex is TaskCanceledException)
            return $"Connection timed out after {timeoutSeconds}s";

        if (ex is HttpRequestException httpEx)
        {
            if (httpEx.InnerException is System.Net.Sockets.SocketException sockEx)
            {
                return $"Host unreachable (DNS/Network: {sockEx.Message.TrimEnd('.')})";
            }

            if (!string.IsNullOrWhiteSpace(httpEx.Message))
            {
                var msg = httpEx.Message;
                var colonIdx = msg.IndexOf(':');
                return colonIdx > 0 && colonIdx < msg.Length - 1
                    ? msg.Substring(colonIdx + 1).Trim()
                    : msg;
            }

            return "HTTP connection failed";
        }

        return ex.Message;
    }

    private void ApplyProbeResult(ProbeResult result, DateTime utcNow)
    {
        var installation = result.Installation;
        var wasHealthy = installation.HealthCheckPassing;
        var previousFails = installation.ConsecutiveHealthCheckFails;
        var pluginKey =
            installation.PluginDefinition?.Key ?? installation.PluginDefinitionId.ToString();

        installation.HealthCheckPassing = result.IsSuccess;
        installation.LastHealthCheckAt = utcNow;

        if (result.IsSuccess)
        {
            installation.ConsecutiveHealthCheckFails = 0;

            if (!wasHealthy)
            {
                logger.LogInformation(
                    "Plugin {Key} (Installation {Id}) RECOVERED to healthy state (after {Fails} consecutive failures)",
                    pluginKey,
                    installation.Id,
                    previousFails
                );
            }
        }
        else
        {
            installation.ConsecutiveHealthCheckFails++;
            var currentFails = installation.ConsecutiveHealthCheckFails;
            var backoff = GetBackoffDuration(currentFails);

            if (wasHealthy)
            {
                // First failure transition
                logger.LogWarning(
                    "Plugin {Key} (Installation {Id}) health check probe FAILED: {Reason}. Consecutive fails: {Fails}. Next retry in {Backoff}.",
                    pluginKey,
                    installation.Id,
                    result.ErrorReason,
                    currentFails,
                    FormatTimeSpan(backoff)
                );
            }
            else if (currentFails == 3)
            {
                // Circuit Breaker Tripped to OPEN
                logger.LogWarning(
                    "Plugin {Key} (Installation {Id}) circuit breaker TRIPPED to OPEN after {Fails} consecutive failures: {Reason}. Backing off for {Backoff}.",
                    pluginKey,
                    installation.Id,
                    currentFails,
                    result.ErrorReason,
                    FormatTimeSpan(backoff)
                );
            }
            else
            {
                // Subsequent failed trial probe during backoff
                logger.LogWarning(
                    "Plugin {Key} (Installation {Id}) trial probe failed: {Reason} (consecutive fails: {Fails}). Next backoff: {Backoff}.",
                    pluginKey,
                    installation.Id,
                    result.ErrorReason,
                    currentFails,
                    FormatTimeSpan(backoff)
                );
            }
        }

        installationRepo.Update(installation);
    }

    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalMinutes < 60)
            return $"{ts.TotalMinutes:0}m";
        if (ts.TotalHours < 24)
            return $"{ts.TotalHours:0.#}h";
        return $"{ts.TotalDays:0.#}d";
    }
}
