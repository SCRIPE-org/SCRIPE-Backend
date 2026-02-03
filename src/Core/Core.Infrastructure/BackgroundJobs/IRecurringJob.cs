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
/// Marker interface for jobs that should be registered automatically.
/// </summary>
public interface IAutoRegisteredJob : IRecurringJob
{
    /// <summary>
    /// Unique job identifier for Hangfire.
    /// </summary>
    string JobId { get; }

    /// <summary>
    /// CRON expression for scheduling (e.g., "0 3 * * *" = 3:00 AM daily).
    /// </summary>
    string CronExpression { get; }
}
