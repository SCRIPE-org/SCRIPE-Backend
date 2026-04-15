using Core.Domain.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Background job that cleans up old webhook delivery logs.
///
/// - Runs daily at 4:00 AM (configurable)
/// - Deletes logs where Status = Delivered AND CreatedAt < now - RetentionDays
/// - NEVER deletes Retrying or DeadLettered logs (preserve for replay/audit)
/// - Batch deletes to avoid long transactions
///
/// Config (appsettings.json):
///   "BackgroundJobs": {
///     "WebhookLogCleanup": {
///       "RetentionDays": 90,
///       "BatchSize": 1000
///     },
///     "Jobs": {
///       "webhook-log-cleanup": { "Enabled": true, "CronExpression": "0 4 * * *" }
///     }
///   }
/// </summary>
public sealed class WebhookLogCleanupJob : RecurringJobBase, IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;

    public override string JobId => "webhook-log-cleanup";
    public string CronExpression => "0 4 * * *"; // Daily at 4:00 AM

    private int RetentionDays =>
        _configuration.GetValue("BackgroundJobs:WebhookLogCleanup:RetentionDays", 90);

    private int BatchSize =>
        _configuration.GetValue("BackgroundJobs:WebhookLogCleanup:BatchSize", 1000);

    public WebhookLogCleanupJob(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<WebhookLogCleanupJob> logger
    ) : base(logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
    }

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();

        var cutoffDate = DateTime.UtcNow.AddDays(-RetentionDays);

        Logger.LogInformation(
            "[{JobId}] Cleaning up webhook delivery logs older than {Cutoff} (RetentionDays={Days})",
            JobId, cutoffDate, RetentionDays
        );

        var totalDeleted = 0;
        int batchDeleted;

        do
        {
            batchDeleted = await repo.CleanupOldLogsAsync(cutoffDate, BatchSize, ct);
            totalDeleted += batchDeleted;

            if (batchDeleted > 0)
            {
                Logger.LogDebug("[{JobId}] Deleted batch of {Count} logs", JobId, batchDeleted);
            }
        }
        while (batchDeleted == BatchSize); // Continue if batch was full (more to delete)

        Logger.LogInformation(
            "[{JobId}] Cleanup complete: {Total} logs deleted (retention: {Days} days)",
            JobId, totalDeleted, RetentionDays
        );
    }
}
