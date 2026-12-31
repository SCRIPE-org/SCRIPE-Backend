using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Webhook dispatch service — dispatches events to matching subscribers.
///
/// NEW DESIGN (persistent retry):
///   1. DispatchAsync creates a delivery log per subscriber with Status=Pending
///   2. First attempt is immediate and synchronous (no added latency for 95% success case)
///   3. On failure → Status=Retrying, NextRetryAt=now+backoff (persisted to DB)
///   4. WebhookRetryJob picks up due retries every 60s
///   5. After all retries exhausted → Status=DeadLettered, subscription.FailedDeliveries++
///
/// Stats are now updated atomically per-event (not per-attempt):
///   - +1 TotalDeliveries at dispatch time
///   - +1 SuccessfulDeliveries when ANY attempt succeeds
///   - +1 FailedDeliveries when all attempts exhaust (dead-lettered)
/// </summary>
public sealed class WebhookService : IWebhookService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IWebhookDeliveryEngine _engine;
    private readonly IHostEnvironment _env;
    private readonly ILogger<WebhookService> _logger;
    private readonly bool _deferCommandDeliveryToBackground;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    /// <summary>
    /// Retry backoff delays (exponential).
    /// Applied AFTER each failed attempt:
    /// Attempt 1 fails → retry in 10s, Attempt 2 fails → retry in 60s, etc.
    /// </summary>
    internal static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(10), // After attempt 1 fails
        TimeSpan.FromSeconds(60), // After attempt 2 fails
        TimeSpan.FromMinutes(5), // After attempt 3 fails
        TimeSpan.FromMinutes(30), // After attempt 4 fails (final)
    ];

    public WebhookService(
        IServiceScopeFactory scopeFactory,
        IWebhookDeliveryEngine engine,
        IHostEnvironment env,
        ILogger<WebhookService> logger,
        IOptions<WebhookDispatchOptions>? dispatchOptions = null
    )
    {
        _scopeFactory = scopeFactory;
        _engine = engine;
        _env = env;
        _logger = logger;
        _deferCommandDeliveryToBackground =
            dispatchOptions?.Value.DeferCommandDeliveryToBackground ?? false;
    }

    /// <inheritdoc />
    public async Task DispatchAsync(
        string eventType,
        object payload,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();
        var uow =
            (IUnitOfWork?)scope.ServiceProvider.GetService<IWebhookUnitOfWork>()
            ?? scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var subs = await repo.GetActiveByEventAsync(eventType, ct);

        // ─── Scope matching ──────────────────────────────────────────
        subs = subs.Where(sub =>
            {
                switch (sub.Scope)
                {
                    case WebhookScope.PlatformOnly:
                        return tenantId is null;

                    case WebhookScope.AllTenants:
                        return true;

                    case WebhookScope.TenantOnly:
                        return tenantId.HasValue && sub.TenantId == tenantId.Value;

                    case WebhookScope.TenantWithChildren:
                        if (!tenantId.HasValue)
                            return false;
                        if (sub.TenantId == tenantId.Value)
                            return true;
                        return true; // Verified in second pass below

                    default:
                        return false;
                }
            })
            .ToList();

        // Second pass: verify hierarchy for TenantWithChildren subscriptions
        if (
            tenantId.HasValue
            && subs.Any(s =>
                s.Scope == WebhookScope.TenantWithChildren && s.TenantId != tenantId.Value
            )
        )
        {
            var filteredSubs = new List<WebhookSubscription>();
            foreach (var sub in subs)
            {
                if (sub.TenantId == tenantId.Value || sub.Scope != WebhookScope.TenantWithChildren)
                {
                    filteredSubs.Add(sub);
                    continue;
                }

                if (
                    await IsDescendantTenantAsync(
                        scope.ServiceProvider,
                        sub.TenantId.GetValueOrDefault(),
                        tenantId.Value,
                        ct
                    )
                )
                    filteredSubs.Add(sub);
            }
            subs = filteredSubs;
        }

        if (subs.Count == 0)
        {
            _logger.LogDebug("No active webhook subscribers for event {EventType}", eventType);
            return;
        }

        var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);

        _logger.LogInformation(
            "Dispatching webhook event '{EventType}' to {Count} subscriber(s)",
            eventType,
            subs.Count
        );

        // ─── Persistent dispatch: first attempt per subscriber ────────
        foreach (var sub in subs)
        {
            try
            {
                await DispatchToSubscriberAsync(
                    repo,
                    uow,
                    sub,
                    eventType,
                    payloadJson,
                    tenantId,
                    ct
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "Error dispatching webhook to {SubId}: {Reason}",
                    sub.Id,
                    ex.Message
                );
            }
        }
    }

    /// <summary>
    /// Dispatch a single event to one subscriber.
    /// First attempt is immediate. On failure, queues for persistent retry.
    /// </summary>
    private async Task DispatchToSubscriberAsync(
        IWebhookRepository repo,
        IUnitOfWork uow,
        WebhookSubscription sub,
        string eventType,
        string payloadJson,
        Guid? eventTenantId,
        CancellationToken ct
    )
    {
        var eventDeliveryId = Guid.NewGuid();
        var maxAttempts = sub.MaxRetries + 1; // 1 initial + N retries

        // Increment TotalDeliveries atomically (counts EVENTS, not attempts)
        await repo.IncrementStatsAtomicAsync(
            sub.Id,
            incrementTotal: true,
            incrementSuccess: false,
            incrementFailed: false,
            ct
        );

        if (_deferCommandDeliveryToBackground)
        {
            var utcNow = DateTime.UtcNow;
            var boundedPayload = WebhookDeliveryEngine.TruncatePayload(payloadJson);
            var queuedLog = new WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = sub.Id,
                TenantId = sub.TenantId,
                EventDeliveryId = eventDeliveryId,
                EventTenantId = eventTenantId,
                EventType = eventType,
                PayloadJson = boundedPayload,
                RequestUrl = sub.Url,
                RequestHeaders = null,
                HttpStatusCode = 0,
                ResponseBody = null,
                AttemptNumber = 0,
                LatencyMs = 0,
                IsSuccess = false,
                ErrorMessage = null,
                Status = DeliveryStatus.Retrying,
                NextRetryAt = utcNow,
                MaxAttempts = maxAttempts,
                CreatedAt = utcNow,
            };

            await repo.AddDeliveryLogAsync(queuedLog, ct);
            await uow.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Webhook queued for background delivery: {SubId} -> host {Host} ({EventType})",
                sub.Id,
                GetSafeHost(sub.Url),
                eventType
            );
            return;
        }

        // ─── First attempt (synchronous) ────────────────────────────
        var log = await _engine.DeliverAsync(
            sub,
            eventType,
            payloadJson,
            eventDeliveryId,
            1,
            eventTenantId,
            ct
        );
        log.MaxAttempts = maxAttempts;

        if (log.IsSuccess)
        {
            log.Status = DeliveryStatus.Delivered;
            await repo.AddDeliveryLogAsync(log, ct);

            // Increment success atomically
            await repo.IncrementStatsAtomicAsync(
                sub.Id,
                incrementTotal: false,
                incrementSuccess: true,
                incrementFailed: false,
                ct
            );

            // Update ONLY non-stats fields to avoid overwriting atomic increments.
            // The sub entity in memory has stale stats (pre-increment values),
            // so we must NOT let EF write those back to DB.
            sub.ConsecutiveFailures = 0;
            sub.LastDeliveryAt = log.CreatedAt;
            sub.LastDeliveryStatus = $"{log.HttpStatusCode} OK";
            await repo.UpdateSubscriptionStatusAsync(sub, ct);
            await uow.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Webhook delivered: {SubId} -> host {Host} ({EventType}) in {LatencyMs}ms",
                sub.Id,
                GetSafeHost(sub.Url),
                eventType,
                Math.Round(log.LatencyMs)
            );
        }
        else
        {
            // First attempt failed — queue for persistent retry
            if (maxAttempts > 1)
            {
                log.Status = DeliveryStatus.Retrying;
                log.NextRetryAt = DateTime.UtcNow + GetRetryDelay(1);
            }
            else
            {
                // No retries configured — dead letter immediately
                log.Status = DeliveryStatus.DeadLettered;
                await repo.IncrementStatsAtomicAsync(
                    sub.Id,
                    incrementTotal: false,
                    incrementSuccess: false,
                    incrementFailed: true,
                    ct
                );
                sub.ConsecutiveFailures++;
                CheckAutoDisable(sub);
            }

            await repo.AddDeliveryLogAsync(log, ct);

            sub.LastDeliveryAt = log.CreatedAt;
            sub.LastDeliveryStatus =
                log.HttpStatusCode > 0
                    ? $"HTTP {log.HttpStatusCode}"
                    : log.ErrorMessage ?? "Unknown error";

            // Update ONLY non-stats fields to avoid overwriting atomic increments
            await repo.UpdateSubscriptionStatusAsync(sub, ct);
            await uow.SaveChangesAsync(ct);

            _logger.LogWarning(
                "Webhook delivery failed (attempt 1/{Max}): {SubId} -> host {Host} = {Status}",
                maxAttempts,
                sub.Id,
                GetSafeHost(sub.Url),
                log.HttpStatusCode > 0 ? $"HTTP {log.HttpStatusCode}" : log.ErrorMessage
            );
        }
    }

    /// <inheritdoc />
    public async Task<WebhookTestResult> TestAsync(Guid subscriptionId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();
        var uow =
            (IUnitOfWork?)scope.ServiceProvider.GetService<IWebhookUnitOfWork>()
            ?? scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var sub = await repo.GetByIdAsync(subscriptionId, ct);
        if (sub is null)
            return new WebhookTestResult(false, 0, 0, null, "Subscription not found.");

        var testPayload = JsonSerializer.Serialize(
            new
            {
                @event = "webhook.test",
                timestamp = DateTimeOffset.UtcNow,
                message = "This is a test ping.",
                subscriptionId = subscriptionId.ToString(),
            },
            JsonOptions
        );

        var eventDeliveryId = Guid.NewGuid();
        var log = await _engine.DeliverAsync(
            sub,
            "webhook.test",
            testPayload,
            eventDeliveryId,
            1,
            sub.TenantId,
            ct
        );
        log.Status = log.IsSuccess ? DeliveryStatus.Delivered : DeliveryStatus.DeadLettered;
        log.MaxAttempts = 1; // Test pings don't retry

        await repo.AddDeliveryLogAsync(log, ct);

        // Development: count test pings in stats for full visibility during testing
        // Production: test pings create delivery logs only — stats reserved for real events
        if (_env.IsDevelopment())
        {
            await repo.IncrementStatsAtomicAsync(
                sub.Id,
                incrementTotal: true,
                incrementSuccess: log.IsSuccess,
                incrementFailed: !log.IsSuccess,
                ct
            );
        }

        // Update last delivery status only
        sub.LastDeliveryAt = log.CreatedAt;
        sub.LastDeliveryStatus =
            log.IsSuccess ? $"{log.HttpStatusCode} OK"
            : log.HttpStatusCode > 0 ? $"HTTP {log.HttpStatusCode}"
            : log.ErrorMessage ?? "Unknown error";
        await repo.UpdateSubscriptionStatusAsync(sub, ct);
        await uow.SaveChangesAsync(ct);

        return new WebhookTestResult(
            log.IsSuccess,
            log.HttpStatusCode,
            Math.Round(log.LatencyMs, 1),
            log.ResponseBody,
            log.ErrorMessage
        );
    }

    // ─── Helpers ──────────────────────────────────────────────────────

    /// <summary>
    /// Get the retry delay for a given attempt number.
    /// </summary>
    internal static TimeSpan GetRetryDelay(int attemptNumber)
    {
        var index = Math.Min(attemptNumber - 1, RetryDelays.Length - 1);
        return RetryDelays[Math.Max(0, index)];
    }

    /// <summary>
    /// Auto-disable subscription if consecutive failures exceed threshold.
    /// </summary>
    private void CheckAutoDisable(WebhookSubscription sub)
    {
        if (sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures)
        {
            sub.IsActive = false;
            sub.LastDeliveryStatus = "Auto-disabled";
            _logger.LogError(
                "Webhook {SubId} auto-disabled after {Failures} consecutive failures",
                sub.Id,
                sub.ConsecutiveFailures
            );
        }
    }

    private static string GetSafeHost(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
            ? uri.Host
            : "invalid-host";

    private static async Task<bool> IsDescendantTenantAsync(
        IServiceProvider sp,
        Guid parentTenantId,
        Guid eventTenantId,
        CancellationToken ct
    )
    {
        try
        {
            var repo = sp.GetRequiredService<IWebhookRepository>();
            return await repo.IsDescendantTenantAsync(parentTenantId, eventTenantId, ct);
        }
        catch
        {
            return false;
        }
    }
}
