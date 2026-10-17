namespace Plugins.Infrastructure.BackgroundJobs;

/// <summary>
/// Configuration options for the Tier 2 plugin health check background job.
/// Bound from configuration section "Plugins:HealthCheck".
/// </summary>
public class PluginHealthCheckOptions
{
    public const string SectionName = "Plugins:HealthCheck";

    /// <summary>
    /// Whether the plugin health check background job is enabled. Default: true.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// When true, synthetic healthy responses are returned for development mock domains
    /// (*.scripe.io, *.example, *.invalid, *.test, *.local, localhost) without sending real network traffic.
    /// Default is false in Production, enabled in Development.
    /// </summary>
    public bool SimulateDevMocks { get; set; } = false;

    /// <summary>
    /// Probe HTTP timeout in seconds. Default: 5 seconds.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// Maximum concurrent HTTP health check requests per tick. Default: 20.
    /// </summary>
    public int MaxConcurrentChecks { get; set; } = 20;

    /// <summary>
    /// Number of shards for staggered sampling across the hour. Default: 6 (every ~30 min).
    /// </summary>
    public int ShardCount { get; set; } = 6;

    /// <summary>
    /// Window in minutes after which an installation is considered stale and re-checked regardless of shard. Default: 25.
    /// </summary>
    public int StaleWindowMinutes { get; set; } = 25;
}
