using Hangfire;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Base class for recurring jobs with common functionality.
/// Provides logging, error handling, and execution timing.
/// </summary>
public abstract class RecurringJobBase : IRecurringJob
{
    protected readonly ILogger Logger;

    protected RecurringJobBase(ILogger logger)
    {
        Logger = logger;
    }

    public abstract string JobId { get; }
    
    /// <summary>
    /// Override this to implement job logic.
    /// </summary>
    protected abstract Task ExecuteJobAsync(CancellationToken ct);

    /// <summary>
    /// Entry point called by Hangfire. Handles logging and error handling.
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [60, 300, 900])]
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var startTime = DateTime.UtcNow;
        Logger.LogInformation("[{JobId}] Starting execution at {StartTime}", JobId, startTime);

        try
        {
            await ExecuteJobAsync(ct);
            
            var duration = DateTime.UtcNow - startTime;
            Logger.LogInformation("[{JobId}] Completed successfully in {Duration:F2}s", JobId, duration.TotalSeconds);
        }
        catch (OperationCanceledException)
        {
            Logger.LogWarning("[{JobId}] Execution was cancelled", JobId);
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "[{JobId}] Failed with error: {Message}", JobId, ex.Message);
            throw; // Re-throw to trigger Hangfire retry
        }
    }
}
