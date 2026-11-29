using Core.Domain.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Background job that cleans up old webhook delivery logs.
/// </summary>
[JobOwnership("Identity")]
public sealed partial class WebhookLogCleanupJob : RecurringJobBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;

    public override string JobId => "webhook-log-cleanup";
    public override string CronExpression => "0 4 * * *";

    private int RetentionDays =>
        _configuration.GetValue("BackgroundJobs:WebhookLogCleanup:RetentionDays", 90);

    private int BatchSize =>
        _configuration.GetValue("BackgroundJobs:WebhookLogCleanup:BatchSize", 1000);

    public WebhookLogCleanupJob(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<WebhookLogCleanupJob> logger
    )
        : base(logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
    }

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();

        var cutoffDate = DateTime.UtcNow.AddDays(-RetentionDays);

        LogStartingCleanup(Logger, JobId, cutoffDate, RetentionDays);

        var totalDeleted = 0;
        int batchDeleted;

        do
        {
            batchDeleted = await repo.CleanupOldLogsAsync(cutoffDate, BatchSize, ct);
            totalDeleted += batchDeleted;

            if (batchDeleted > 0)
            {
                LogBatchDeleted(Logger, JobId, batchDeleted);
            }
        } while (batchDeleted == BatchSize);

        LogCleanupComplete(Logger, JobId, totalDeleted, RetentionDays);
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Cleaning up webhook delivery logs older than {Cutoff} (RetentionDays={Days})"
    )]
    private static partial void LogStartingCleanup(
        ILogger logger,
        string jobId,
        DateTime cutoff,
        int days
    );

    [LoggerMessage(Level = LogLevel.Debug, Message = "[{JobId}] Deleted batch of {Count} logs")]
    private static partial void LogBatchDeleted(ILogger logger, string jobId, int count);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Cleanup complete: {Total} logs deleted (retention: {Days} days)"
    )]
    private static partial void LogCleanupComplete(
        ILogger logger,
        string jobId,
        int total,
        int days
    );

    #endregion
}
