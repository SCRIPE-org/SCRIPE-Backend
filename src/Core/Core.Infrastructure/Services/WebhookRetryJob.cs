using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Background job that processes the persistent webhook retry queue.
///
/// Flow:
///   1. Pick up delivery logs with Status=Retrying AND NextRetryAt <= now
///   2. Re-fetch the subscription (may be disabled/deleted)
///   3. Execute delivery via IWebhookDeliveryEngine
///   4. On success → Status=Delivered, clear NextRetryAt, increment SuccessfulDeliveries
///   5. On failure → increment AttemptNumber:
///      - If more attempts remain → set NextRetryAt with backoff
///      - If exhausted → Status=DeadLettered, increment FailedDeliveries
///
/// Runs every 60 seconds by default (configurable in appsettings.json).
/// </summary>
public sealed class WebhookRetryJob : RecurringJobBase, IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private const int RetryBatchSize = 50;

    public override string JobId => "webhook-retry";
    public string CronExpression => "* * * * *"; // Every minute

    public WebhookRetryJob(
        IServiceScopeFactory scopeFactory,
        ILogger<WebhookRetryJob> logger
    ) : base(logger)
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
            return; // Nothing to process

        Logger.LogInformation("[{JobId}] Processing {Count} due retries", JobId, dueRetries.Count);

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
                Logger.LogError(ex, "[{JobId}] Error processing retry for log {LogId}", JobId, log.Id);
            }
        }

        Logger.LogInformation(
            "[{JobId}] Processed {Processed} retries: {Success} delivered, {DL} dead-lettered",
            JobId, processedCount, successCount, deadLetteredCount
        );
    }

    private async Task ProcessSingleRetryAsync(
        IWebhookRepository repo,
        IWebhookDeliveryEngine engine,
        IUnitOfWork uow,
        Core.Domain.Entities.WebhookDeliveryLog log,
        CancellationToken ct)
    {
        // Fetch subscription — may have been deleted or disabled since queuing
        var sub = await repo.GetByIdAsync(log.SubscriptionId, ct);
        if (sub is null)
        {
            // Subscription deleted — discard the retry
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;
            log.ErrorMessage = "Subscription deleted — retry discarded.";
            await repo.UpdateDeliveryLogAsync(log, ct);
            await uow.SaveChangesAsync(ct);
            return;
        }

        if (!sub.IsActive)
        {
            // Subscription disabled — dead-letter but keep the log
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;
            log.ErrorMessage = "Subscription disabled — retry discarded.";
            await repo.UpdateDeliveryLogAsync(log, ct);
            await uow.SaveChangesAsync(ct);
            return;
        }

        // Execute delivery
        var nextAttempt = log.AttemptNumber + 1;
        var result = await engine.DeliverAsync(sub, log.EventType, log.PayloadJson, log.EventDeliveryId, nextAttempt, log.EventTenantId, ct);

        // Update the existing log with result of THIS attempt
        log.AttemptNumber = nextAttempt;
        log.HttpStatusCode = result.HttpStatusCode;
        log.ResponseBody = result.ResponseBody;
        log.ErrorMessage = result.ErrorMessage;
        log.LatencyMs = result.LatencyMs;
        log.IsSuccess = result.IsSuccess;
        log.RequestHeaders = result.RequestHeaders;

        if (result.IsSuccess)
        {
            // SUCCESS — delivery complete
            log.Status = DeliveryStatus.Delivered;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures = 0;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = $"{result.HttpStatusCode} OK";

            // Atomic stats: +1 success
            await repo.IncrementStatsAtomicAsync(sub.Id, incrementTotal: false, incrementSuccess: true, incrementFailed: false, ct);
        }
        else if (nextAttempt >= log.MaxAttempts)
        {
            // ALL RETRIES EXHAUSTED — dead letter
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures++;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = result.HttpStatusCode > 0
                ? $"HTTP {result.HttpStatusCode}"
                : result.ErrorMessage ?? "Unknown error";

            // Atomic stats: +1 failed
            await repo.IncrementStatsAtomicAsync(sub.Id, incrementTotal: false, incrementSuccess: false, incrementFailed: true, ct);

            // Auto-disable check
            if (sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures)
            {
                sub.IsActive = false;
                sub.LastDeliveryStatus = "Auto-disabled";
                Logger.LogError(
                    "Webhook {SubId} auto-disabled after {Failures} consecutive failures",
                    sub.Id, sub.ConsecutiveFailures);
            }

            Logger.LogWarning(
                "Webhook delivery dead-lettered: {SubId} → {Url} ({EventType}) after {Attempts} attempts",
                sub.Id, sub.Url, log.EventType, nextAttempt);
        }
        else
        {
            // RETRY AGAIN — schedule next attempt with backoff
            log.Status = DeliveryStatus.Retrying;
            log.NextRetryAt = DateTime.UtcNow + WebhookService.GetRetryDelay(nextAttempt);

            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = result.HttpStatusCode > 0
                ? $"HTTP {result.HttpStatusCode} (retrying)"
                : $"{result.ErrorMessage ?? "Error"} (retrying)";

            Logger.LogWarning(
                "Webhook retry scheduled: {SubId} attempt {Attempt}/{Max} at {NextRetry}",
                sub.Id, nextAttempt, log.MaxAttempts, log.NextRetryAt);
        }

        await repo.UpdateDeliveryLogAsync(log, ct);
        await repo.UpdateSubscriptionStatusAsync(sub, ct);
        await uow.SaveChangesAsync(ct);
    }
}
