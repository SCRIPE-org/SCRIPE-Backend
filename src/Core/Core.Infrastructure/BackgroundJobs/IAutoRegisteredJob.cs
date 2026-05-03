namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// The single contract for recurring background jobs discovered by all providers.
/// </summary>
public interface IAutoRegisteredJob
{
    /// <summary>
    /// Unique job identifier. Convention: "{module}-{purpose}".
    /// </summary>
    string JobId { get; }

    /// <summary>
    /// Five-field standard CRON expression for scheduling.
    /// </summary>
    string CronExpression { get; }

    /// <summary>
    /// Whether this job is enabled by default.
    /// </summary>
    bool Enabled => true;

    /// <summary>
    /// Execute the job logic.
    /// </summary>
    Task ExecuteAsync(CancellationToken ct = default);
}
