namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Base interface for all recurring jobs.
/// Provides a consistent contract for job execution.
/// </summary>
public interface IRecurringJob
{
    /// <summary>
    /// Execute the job.
    /// </summary>
    Task ExecuteAsync(CancellationToken ct = default);
}

/// <summary>
/// Marker interface for jobs that should be registered automatically
/// with any provider (Native, Hangfire, Quartz).
///
/// Each job declares its own defaults (JobId, CronExpression, Enabled).
/// These can be overridden from appsettings.json via the config section:
///
///   "BackgroundJobs": {
///     "Jobs": {
///       "{JobId}": {
///         "Enabled": true,
///         "CronExpression": "0 3 * * *"
///       }
///     }
///   }
///
/// The job reads config at runtime, falling back to its hardcoded defaults.
/// </summary>
public interface IAutoRegisteredJob : IRecurringJob
{
    /// <summary>
    /// Unique job identifier (used as Hangfire RecurringJob ID, Quartz JobKey, and config key).
    /// Convention: "{module}-{purpose}" e.g. "entitlements-dunning-notification".
    /// </summary>
    string JobId { get; }

    /// <summary>
    /// CRON expression for scheduling (5-field standard CRON).
    /// Examples: "0 3 * * *" = 3:00 AM daily, "*/5 * * * *" = every 5 minutes.
    /// Can be overridden from appsettings.json > BackgroundJobs:Jobs:{JobId}:CronExpression.
    /// </summary>
    string CronExpression { get; }

    /// <summary>
    /// Whether this job is enabled. Default: true.
    /// Can be overridden from appsettings.json > BackgroundJobs:Jobs:{JobId}:Enabled.
    /// </summary>
    bool Enabled => true;
}

/// <summary>
/// Shared settings class that maps to a single job entry in appsettings.json.
/// Used by BackgroundJobsConfiguration to override job defaults.
///
/// Config path: "BackgroundJobs:Jobs:{JobId}"
/// </summary>
public class RecurringJobSettings
{
    /// <summary>
    /// Whether the job is enabled. If null, uses the job's own default (true).
    /// </summary>
    public bool? Enabled { get; set; }

    /// <summary>
    /// CRON expression override. If null, uses the job's own default.
    /// </summary>
    public string? CronExpression { get; set; }
}
