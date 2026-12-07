using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Base class for recurring jobs with logging, error handling, and execution timing.
/// Provider-agnostic: no Hangfire or Quartz dependencies.
/// </summary>
public abstract partial class RecurringJobBase : IAutoRegisteredJob
{
    protected ILogger Logger { get; }

    protected RecurringJobBase(ILogger logger)
    {
        Logger = logger;
    }

    public abstract string JobId { get; }
    public abstract string CronExpression { get; }

    /// <summary>
    /// Override this to implement job logic.
    /// </summary>
    protected abstract Task ExecuteJobAsync(CancellationToken ct);

    /// <summary>
    /// Entry point called by any provider. Handles logging and error handling.
    /// </summary>
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var startTime = DateTime.UtcNow;
        LogJobStarting(Logger, JobId, startTime);

        try
        {
            using var _ = RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                $"RecurringJobBase:{JobId}"
            );
            await ExecuteJobAsync(ct);

            var duration = DateTime.UtcNow - startTime;
            LogJobCompleted(Logger, JobId, duration.TotalSeconds);
        }
        catch (OperationCanceledException)
        {
            LogJobCancelled(Logger, JobId);
            throw;
        }
        catch (Exception ex)
        {
            LogJobFailed(Logger, ex, JobId, ex.Message);
            throw;
        }
    }

    #region LoggerMessages

    [LoggerMessage(Level = LogLevel.Debug, Message = "[{JobId}] Starting execution at {StartTime}")]
    private static partial void LogJobStarting(ILogger logger, string jobId, DateTime startTime);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "[{JobId}] Completed successfully in {Duration:F2}s"
    )]
    private static partial void LogJobCompleted(ILogger logger, string jobId, double duration);

    [LoggerMessage(Level = LogLevel.Warning, Message = "[{JobId}] Execution was cancelled")]
    private static partial void LogJobCancelled(ILogger logger, string jobId);

    [LoggerMessage(Level = LogLevel.Error, Message = "[{JobId}] Failed with error: {Message}")]
    private static partial void LogJobFailed(
        ILogger logger,
        Exception ex,
        string jobId,
        string message
    );

    #endregion
}
