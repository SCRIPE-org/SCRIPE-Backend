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
        var envResolver = scope.ServiceProvider.GetService<IWebhookHostEnvironmentResolver>();
        if (envResolver is not null && !envResolver.IsConfigurationValid)
        {
            LogRetryInvalidHostEnvironment(Logger, JobId);
            return;
        }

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
                // Isolate each item in its own DI scope so a failure never poisons later items.
                using var itemScope = _scopeFactory.CreateScope();
                var itemRepo = itemScope.ServiceProvider.GetRequiredService<IWebhookRepository>();
                var itemEngine =
                    itemScope.ServiceProvider.GetRequiredService<IWebhookDeliveryEngine>();
                var itemEnvResolver =
                    itemScope.ServiceProvider.GetService<IWebhookHostEnvironmentResolver>();

                if (itemEnvResolver is not null && !itemEnvResolver.IsConfigurationValid)
                {
                    LogRetryInvalidHostEnvironment(Logger, JobId);
                    return;
                }

                // Check subscription environment BEFORE claiming so mismatched rows are never lease-starved.
                var precheckSub = await itemRepo.GetByIdIgnoreFiltersAsync(log.SubscriptionId, ct);
                if (
                    itemEnvResolver is not null
                    && precheckSub is not null
                    && precheckSub.Environment != itemEnvResolver.CurrentEnvironment
                )
                {
                    LogRetryEnvironmentMismatch(Logger, JobId, log.Id, precheckSub.Environment);
                    continue;
                }

                // Truncate claimUtc to whole milliseconds so Oracle TIMESTAMP columns compare bit-exact.
                var utcTicks = DateTime.UtcNow.Ticks;
                var claimUtc = new DateTime(
                    utcTicks - (utcTicks % TimeSpan.TicksPerMillisecond),
                    DateTimeKind.Utc
                );
                var leaseUntilUtc = claimUtc + WebhookRetryPolicy.ClaimLeaseDuration;
                var claimed = await itemRepo.TryClaimRetryAsync(
                    log.Id,
                    claimUtc,
                    leaseUntilUtc,
                    ct
                );
                if (!claimed)
                {
                    LogRetryClaimSkipped(Logger, JobId, log.Id);
                    continue;
                }

                var outcome = await ProcessSingleRetryAsync(
                    itemRepo,
                    itemEngine,
                    precheckSub,
                    log,
                    leaseUntilUtc,
                    ct
                );
                if (outcome is null)
                    continue;

                processedCount++;

                if (outcome == DeliveryStatus.Delivered)
                    successCount++;
                else if (outcome == DeliveryStatus.DeadLettered)
                    deadLetteredCount++;
            }
            catch (Exception ex)
            {
                LogRetryError(Logger, ex, JobId, log.Id);
            }
        }

        LogRetrySummary(Logger, JobId, processedCount, successCount, deadLetteredCount);
    }

    private async Task<DeliveryStatus?> ProcessSingleRetryAsync(
        IWebhookRepository repo,
        IWebhookDeliveryEngine engine,
        Core.Domain.Entities.WebhookSubscription? sub,
        Core.Domain.Entities.WebhookDeliveryLog log,
        DateTime leaseUntilUtc,
        CancellationToken ct
    )
    {
        // This job runs with no ambient tenant (CurrentTenantId resolves to null), so the
        // ordinary filtered GetByIdAsync would collapse to "TenantId == null" and silently
        // dead-letter every real tenant's webhook retry on first attempt. See
        // SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4.
        if (sub is null)
        {
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;
            log.ErrorMessage = "Subscription deleted; retry discarded.";
            var discarded = await repo.TryCompleteRetryAsync(log, leaseUntilUtc, ct);
            if (!discarded)
            {
                LogRetryLeaseLost(Logger, JobId, log.Id);
                return null;
            }
            return log.Status;
        }

        if (!sub.IsActive)
        {
            log.Status = DeliveryStatus.DeadLettered;
            log.NextRetryAt = null;
            log.ErrorMessage = "Subscription disabled; retry discarded.";
            var discarded = await repo.TryCompleteRetryAsync(log, leaseUntilUtc, ct);
            if (!discarded)
            {
                LogRetryLeaseLost(Logger, JobId, log.Id);
                return null;
            }
            return log.Status;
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
        var incrementSuccess = false;
        var incrementFailed = false;
        var deadLettered = false;
        var autoDisabled = false;

        if (result.IsSuccess)
        {
            log.Status = DeliveryStatus.Delivered;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures = 0;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = $"{result.HttpStatusCode} OK";
            incrementSuccess = true;
        }
        else if (
            WebhookRetryPolicy.ShouldDeadLetterImmediately(
                result.HttpStatusCode,
                result.ErrorMessage
            )
            || nextAttempt >= log.MaxAttempts
        )
        {
            log.Status = sub.DeadLetterEnabled
                ? DeliveryStatus.DeadLettered
                : DeliveryStatus.Failed;
            log.NextRetryAt = null;

            sub.ConsecutiveFailures++;
            sub.LastDeliveryAt = DateTime.UtcNow;
            sub.LastDeliveryStatus = TruncateStatus(
                result.HttpStatusCode > 0
                    ? $"HTTP {result.HttpStatusCode}"
                    : result.ErrorMessage ?? "Unknown error"
            );
            incrementFailed = true;
            deadLettered = sub.DeadLetterEnabled;

            if (sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures)
            {
                sub.IsActive = false;
                sub.LastDeliveryStatus = "Auto-disabled";
                autoDisabled = true;
            }
        }
        else
        {
            log.Status = DeliveryStatus.Retrying;
            log.NextRetryAt =
                DateTime.UtcNow
                + WebhookRetryPolicy.ComputeNextRetryDelay(
                    sub,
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
        }

        // Commit the fenced delivery-log transition BEFORE touching subscription counters so a
        // stalled worker whose lease was reclaimed never overwrites finalized state or double-counts.
        var completed = await repo.TryCompleteRetryAsync(log, leaseUntilUtc, ct);
        if (!completed)
        {
            LogRetryLeaseLost(Logger, JobId, log.Id);
            return null;
        }

        if (incrementSuccess || incrementFailed)
        {
            await repo.IncrementStatsAtomicAsync(
                sub.Id,
                incrementTotal: false,
                incrementSuccess: incrementSuccess,
                incrementFailed: incrementFailed,
                ct
            );
        }

        await repo.UpdateSubscriptionStatusAsync(sub, ct);

        if (autoDisabled)
            LogAutoDisabled(Logger, sub.Id, sub.ConsecutiveFailures);

        if (deadLettered)
            LogDeadLettered(Logger, sub.Id, safeHost, log.EventType, nextAttempt);
        else if (log.Status == DeliveryStatus.Failed)
            LogDeliveryFailed(Logger, sub.Id, safeHost, log.EventType, nextAttempt);
        else if (log.Status == DeliveryStatus.Retrying)
            LogRetryScheduled(Logger, sub.Id, nextAttempt, log.MaxAttempts, log.NextRetryAt);

        return log.Status;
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
        Level = LogLevel.Warning,
        Message = "[{JobId}] Skipping completion for delivery log {LogId}; claim lease expired or was reclaimed"
    )]
    private static partial void LogRetryLeaseLost(ILogger logger, string jobId, Guid logId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "[{JobId}] Skipping delivery log {LogId}; subscription environment {Environment} does not match host environment"
    )]
    private static partial void LogRetryEnvironmentMismatch(
        ILogger logger,
        string jobId,
        Guid logId,
        WebhookEnvironment environment
    );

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
        Message = "Webhook delivery permanently failed (DLQ disabled): {SubId} to {Host} ({EventType}) after {Attempts} attempts"
    )]
    private static partial void LogDeliveryFailed(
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

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "[{JobId}] Skipping webhook retry processing: Webhooks:HostEnvironment configuration is invalid"
    )]
    private static partial void LogRetryInvalidHostEnvironment(ILogger logger, string jobId);

    #endregion
}
