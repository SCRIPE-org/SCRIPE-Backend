using Core.Application.Abstractions;
using Core.Application.Features.Webhooks;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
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
    public const string DispatchLockKey = "job:webhook-retry:dispatch-lock";
    private static readonly TimeSpan DispatchLockExpiry = TimeSpan.FromMinutes(5);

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
        var distributedLock = scope.ServiceProvider.GetService<IDistributedLock>();
        await using var lockHandle =
            distributedLock is not null
                ? await distributedLock.TryAcquireAsync(DispatchLockKey, DispatchLockExpiry, ct)
                : null;

        if (distributedLock is not null && lockHandle is null)
        {
            LogLockHeld(Logger, JobId, DispatchLockKey);
            return;
        }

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
                var claimUtc = DateTime.UtcNow;
                var claimed = await repo.TryClaimRetryAsync(
                    log.Id,
                    claimUtc,
                    claimUtc + WebhookRetryPolicy.ClaimLeaseDuration,
                    ct
                );
                if (!claimed)
                {
                    LogRetryClaimSkipped(Logger, JobId, log.Id);
                    continue;
                }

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

        var safeHost = WebhookRetryPolicy.GetSafeLogHost(sub.Url);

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
        else if (
            WebhookRetryPolicy.ShouldDeadLetterImmediately(
                result.HttpStatusCode,
                result.ErrorMessage
            )
            || nextAttempt >= log.MaxAttempts
        )
        {
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures++;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = TruncateStatus(
                result.HttpStatusCode > 0
                    ? $"HTTP {result.HttpStatusCode}"
                    : result.ErrorMessage ?? "Unknown error"
            );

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

            LogDeadLettered(Logger, sub.Id, safeHost, log.EventType, nextAttempt);
        }
        else
        {
            log.Status = DeliveryStatus.Retrying;
            log.NextRetryAt =
                DateTime.UtcNow
                + WebhookRetryPolicy.ComputeNextRetryDelay(
                    nextAttempt,
                    result.HttpStatusCode,
                    result.RetryAfterHint,
                    Random.Shared.NextDouble()
                );

            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = TruncateStatus(
                result.HttpStatusCode > 0
                    ? $"HTTP {result.HttpStatusCode} (retrying)"
                    : $"{result.ErrorMessage ?? "Error"} (retrying)"
            );

            LogRetryScheduled(Logger, sub.Id, nextAttempt, log.MaxAttempts, log.NextRetryAt);
        }

        await repo.UpdateDeliveryLogAsync(log, ct);
        await repo.UpdateSubscriptionStatusAsync(sub, ct);
        await uow.SaveChangesAsync(ct);
    }

    private static string TruncateStatus(string value) =>
        value.Length <= 200 ? value : value[..200];

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "[{JobId}] Skipping tick because lock {LockKey} is held by another worker"
    )]
    private static partial void LogLockHeld(ILogger logger, string jobId, string lockKey);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "[{JobId}] Skipping delivery log {LogId}; already claimed by another worker"
    )]
    private static partial void LogRetryClaimSkipped(ILogger logger, string jobId, Guid logId);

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
        Message = "Webhook delivery dead-lettered: {SubId} to {Host} ({EventType}) after {Attempts} attempts"
    )]
    private static partial void LogDeadLettered(
        ILogger logger,
        Guid subId,
        string host,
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
