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
public sealed class WebhookRetryJob : RecurringJobBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private const int RetryBatchSize = 50;

    public override string JobId => "webhook-retry";
    public override string CronExpression => "* * * * *";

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
            return;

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
            JobId,
            processedCount,
            successCount,
            deadLetteredCount
        );
    }

    private async Task ProcessSingleRetryAsync(
        IWebhookRepository repo,
        IWebhookDeliveryEngine engine,
        IUnitOfWork uow,
        Core.Domain.Entities.WebhookDeliveryLog log,
        CancellationToken ct)
    {
        var sub = await repo.GetByIdAsync(log.SubscriptionId, ct);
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
            ct);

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
                ct);
        }
        else if (nextAttempt >= log.MaxAttempts)
        {
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures++;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = result.HttpStatusCode > 0
                ? $"HTTP {result.HttpStatusCode}"
                : result.ErrorMessage ?? "Unknown error";

            await repo.IncrementStatsAtomicAsync(
                sub.Id,
                incrementTotal: false,
                incrementSuccess: false,
                incrementFailed: true,
                ct);

            if (sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures)
            {
                sub.IsActive = false;
                sub.LastDeliveryStatus = "Auto-disabled";
                Logger.LogError(
                    "Webhook {SubId} auto-disabled after {Failures} consecutive failures",
                    sub.Id,
                    sub.ConsecutiveFailures);
            }

            Logger.LogWarning(
                "Webhook delivery dead-lettered: {SubId} to {Url} ({EventType}) after {Attempts} attempts",
                sub.Id,
                sub.Url,
                log.EventType,
                nextAttempt);
        }
        else
        {
            log.Status = DeliveryStatus.Retrying;
            log.NextRetryAt = DateTime.UtcNow + WebhookService.GetRetryDelay(nextAttempt);

            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = result.HttpStatusCode > 0
                ? $"HTTP {result.HttpStatusCode} (retrying)"
                : $"{result.ErrorMessage ?? "Error"} (retrying)";

            Logger.LogWarning(
                "Webhook retry scheduled: {SubId} attempt {Attempt}/{Max} at {NextRetry}",
                sub.Id,
                nextAttempt,
                log.MaxAttempts,
                log.NextRetryAt);
        }

        await repo.UpdateDeliveryLogAsync(log, ct);
        await repo.UpdateSubscriptionStatusAsync(sub, ct);
        await uow.SaveChangesAsync(ct);
    }
}
