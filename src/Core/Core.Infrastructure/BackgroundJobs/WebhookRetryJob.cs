using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Background job that processes the persistent webhook retry queue.
/// </summary>
[JobOwnership("Identity")]
public sealed partial class WebhookRetryJob : RecurringJobBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private const int RetryBatchSize = 50;

    public override string JobId => "webhook-retry";
    public override string CronExpression => "* * * * *";

    public WebhookRetryJob(IServiceScopeFactory scopeFactory, ILogger<WebhookRetryJob> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();
        var engine = scope.ServiceProvider.GetRequiredService<IWebhookDeliveryEngine>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var dueRetries = await repo.GetDueRetriesAsync(RetryBatchSize, ct);

        if (dueRetries.Count == 0)
            return;

        LogProcessingRetries(Logger, JobId, dueRetries.Count);

        var processedCount = 0;
        var successCount = 0;
        var deadLetteredCount = 0;

        foreach (var log in dueRetries)
        {
            try
            {
                await ProcessSingleRetryAsync(repo, engine, uow, log, ct);
                processedCount++;

                if (log.Status == DeliveryStatus.Delivered)
                    successCount++;
                else if (log.Status == DeliveryStatus.DeadLettered)
                    deadLetteredCount++;
            }
            catch (Exception ex)
            {
                LogRetryError(Logger, ex, JobId, log.Id);
            }
        }

        LogRetrySummary(Logger, JobId, processedCount, successCount, deadLetteredCount);
    }

    private async Task ProcessSingleRetryAsync(
        IWebhookRepository repo,
        IWebhookDeliveryEngine engine,
        IUnitOfWork uow,
        Core.Domain.Entities.WebhookDeliveryLog log,
        CancellationToken ct
    )
    {
        // This job runs with no ambient tenant (CurrentTenantId resolves to null), so the
        // ordinary filtered GetByIdAsync would collapse to "TenantId == null" and silently
        // dead-letter every real tenant's webhook retry on first attempt. See
        // SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4.
        var sub = await repo.GetByIdIgnoreFiltersAsync(log.SubscriptionId, ct);
        if (sub is null)
        {
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;
            log.ErrorMessage = "Subscription deleted; retry discarded.";
            await repo.UpdateDeliveryLogAsync(log, ct);
            await uow.SaveChangesAsync(ct);
            return;
        }

        if (!sub.IsActive)
        {
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;
            log.ErrorMessage = "Subscription disabled; retry discarded.";
            await repo.UpdateDeliveryLogAsync(log, ct);
            await uow.SaveChangesAsync(ct);
            return;
        }

        var nextAttempt = log.AttemptNumber + 1;
        var result = await engine.DeliverAsync(
            sub,
            log.EventType,
            log.PayloadJson,
            log.EventDeliveryId,
            nextAttempt,
            log.EventTenantId,
            ct
        );

        log.AttemptNumber = nextAttempt;
        log.HttpStatusCode = result.HttpStatusCode;
        log.ResponseBody = result.ResponseBody;
        log.ErrorMessage = result.ErrorMessage;
        log.LatencyMs = result.LatencyMs;
        log.IsSuccess = result.IsSuccess;
        log.RequestHeaders = result.RequestHeaders;

        if (result.IsSuccess)
        {
            log.Status = DeliveryStatus.Delivered;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures = 0;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = $"{result.HttpStatusCode} OK";

            await repo.IncrementStatsAtomicAsync(
                sub.Id,
                incrementTotal: false,
                incrementSuccess: true,
                incrementFailed: false,
                ct
            );
        }
        else if (nextAttempt >= log.MaxAttempts)
        {
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures++;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus =
                result.HttpStatusCode > 0
                    ? $"HTTP {result.HttpStatusCode}"
                    : result.ErrorMessage ?? "Unknown error";

            await repo.IncrementStatsAtomicAsync(
                sub.Id,
                incrementTotal: false,
                incrementSuccess: false,
                incrementFailed: true,
                ct
            );

            if (sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures)
            {
                sub.IsActive = false;
                sub.LastDeliveryStatus = "Auto-disabled";
                LogAutoDisabled(Logger, sub.Id, sub.ConsecutiveFailures);
            }

            LogDeadLettered(Logger, sub.Id, sub.Url, log.EventType, nextAttempt);
        }
        else
        {
            log.Status = DeliveryStatus.Retrying;
            log.NextRetryAt = DateTime.UtcNow + WebhookService.GetRetryDelay(nextAttempt);

            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus =
                result.HttpStatusCode > 0
                    ? $"HTTP {result.HttpStatusCode} (retrying)"
                    : $"{result.ErrorMessage ?? "Error"} (retrying)";

            LogRetryScheduled(Logger, sub.Id, nextAttempt, log.MaxAttempts, log.NextRetryAt);
        }

        await repo.UpdateDeliveryLogAsync(log, ct);
        await repo.UpdateSubscriptionStatusAsync(sub, ct);
        await uow.SaveChangesAsync(ct);
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Processing {Count} due retries"
    )]
    private static partial void LogProcessingRetries(ILogger logger, string jobId, int count);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "[{JobId}] Error processing retry for log {LogId}"
    )]
    private static partial void LogRetryError(
        ILogger logger,
        Exception ex,
        string jobId,
        Guid logId
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Processed {Processed} retries: {Success} delivered, {DL} dead-lettered"
    )]
    private static partial void LogRetrySummary(
        ILogger logger,
        string jobId,
        int processed,
        int success,
        int dl
    );

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Webhook {SubId} auto-disabled after {Failures} consecutive failures"
    )]
    private static partial void LogAutoDisabled(ILogger logger, Guid subId, int failures);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Webhook delivery dead-lettered: {SubId} to {Url} ({EventType}) after {Attempts} attempts"
    )]
    private static partial void LogDeadLettered(
        ILogger logger,
        Guid subId,
        string url,
        string eventType,
        int attempts
    );

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Webhook retry scheduled: {SubId} attempt {Attempt}/{Max} at {NextRetry}"
    )]
    private static partial void LogRetryScheduled(
        ILogger logger,
        Guid subId,
        int attempt,
        int max,
        DateTime? nextRetry
    );

    #endregion
}
