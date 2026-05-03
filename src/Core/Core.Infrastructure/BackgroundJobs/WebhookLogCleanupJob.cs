using Core.Domain.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Background job that cleans up old webhook delivery logs.
/// </summary>
public sealed class WebhookLogCleanupJob : RecurringJobBase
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
            JobId,
            cutoffDate,
            RetentionDays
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
        while (batchDeleted == BatchSize);

        Logger.LogInformation(
            "[{JobId}] Cleanup complete: {Total} logs deleted (retention: {Days} days)",
            JobId,
            totalDeleted,
            RetentionDays
        );
    }
}
