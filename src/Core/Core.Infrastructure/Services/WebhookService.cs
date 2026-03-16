using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Webhook delivery service — dispatches events to matching subscribers.
/// Uses queue-first architecture: each delivery is a background task.
/// Implements HMAC-SHA256 + timestamp signing (Stripe-style).
/// </summary>
public sealed class WebhookService : IWebhookService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookService> _logger;
    private readonly BrandingSettings _brandingSettings;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    /// <summary>
    /// Retry delays (exponential backoff): immediate, 5s, 30s, 5min.
    /// </summary>
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.Zero,
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(5),
    ];

    public WebhookService(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        ILogger<WebhookService> logger,
        IOptions<BrandingSettings> brandingSettings
    )
    {
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _brandingSettings = brandingSettings.Value;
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

        var subs = await repo.GetActiveByEventAsync(eventType, ct);

        // ─── Scope matching ──────────────────────────────────────────
        // System webhooks (TenantId=null): always match
        // Tenant webhooks: match only if TenantId == event's tenantId
        // Hierarchy webhooks: match if event tenant is the webhook's tenant OR a child of it
        subs = subs.Where(sub =>
            {
                // System scope: always matches every event
                if (sub.TenantId is null)
                    return true;

                // No tenant on the event: only system webhooks match
                if (!tenantId.HasValue)
                    return false;

                // Exact tenant match
                if (sub.TenantId == tenantId.Value)
                    return true;

                // Hierarchy match: event tenant is a child of the subscription's tenant
                // We use a simple string contains on HierarchyPath for performance
                if (sub.IncludeChildren)
                {
                    // Hierarchy check is deferred — we'll filter in a second pass below
                    return true; // Allow through, filtered below
                }

                return false;
            })
            .ToList();

        // Second pass: verify hierarchy for IncludeChildren subscriptions
        if (tenantId.HasValue && subs.Any(s => s.IncludeChildren && s.TenantId != tenantId.Value))
        {
            var filteredSubs = new List<WebhookSubscription>();
            foreach (var sub in subs)
            {
                if (sub.TenantId is null || sub.TenantId == tenantId.Value)
                {
                    filteredSubs.Add(sub);
                    continue;
                }

                // sub.IncludeChildren == true and sub.TenantId != tenantId
                // Check if tenantId is a descendant of sub.TenantId
                if (
                    await IsDescendantTenantAsync(
                        scope.ServiceProvider,
                        sub.TenantId.Value,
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

        // Fire-and-forget: each subscriber gets an independent delivery task
        foreach (var sub in subs)
        {
            _ = Task.Run(() => DeliverWithRetryAsync(sub.Id, eventType, payloadJson));
        }
    }

    /// <summary>
    /// Check if eventTenantId is a descendant of parentTenantId
    /// using the tenant's HierarchyPath.
    /// Delegates to IWebhookRepository to avoid cross-module dependency.
    /// </summary>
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

    /// <inheritdoc />
    public async Task<WebhookTestResult> TestAsync(Guid subscriptionId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var sub = await repo.GetByIdAsync(subscriptionId, ct);
        if (sub is null)
            return new WebhookTestResult(false, 0, 0, null, "Subscription not found.");

        var testPayload = JsonSerializer.Serialize(
            new
            {
                @event = "webhook.test",
                timestamp = DateTimeOffset.UtcNow,
                message = $"This is a test ping from {_brandingSettings.PlatformName}.",
                subscriptionId = subscriptionId.ToString(),
            },
            JsonOptions
        );

        var log = await DeliverSingleAsync(sub, "webhook.test", testPayload, 1);

        await repo.AddDeliveryLogAsync(log, ct);
        UpdateSubscriptionStats(sub, log);
        await repo.UpdateAsync(sub, ct);
        await uow.SaveChangesAsync(ct);

        return new WebhookTestResult(
            log.IsSuccess,
            log.HttpStatusCode,
            Math.Round(log.LatencyMs, 1),
            log.ResponseBody,
            log.ErrorMessage
        );
    }

    // ─── Internal Delivery ────────────────────────────────────────────

    /// <summary>
    /// Deliver with retry + exponential backoff. Each attempt is logged.
    /// Auto-disables subscription after MaxConsecutiveFailures.
    /// </summary>
    private async Task DeliverWithRetryAsync(
        Guid subscriptionId,
        string eventType,
        string payloadJson
    )
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IWebhookRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var sub = await repo.GetByIdAsync(subscriptionId, default);
            if (sub is null || !sub.IsActive)
                return;

            var maxAttempts = sub.MaxRetries + 1; // 1 initial + N retries

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                // Wait before retry (first attempt is immediate)
                if (attempt > 1)
                {
                    var delayIndex = Math.Min(attempt - 1, RetryDelays.Length - 1);
                    await Task.Delay(RetryDelays[delayIndex]);

                    // Re-check subscription is still active
                    sub = await repo.GetByIdAsync(subscriptionId, default);
                    if (sub is null || !sub.IsActive)
                        return;
                }

                var log = await DeliverSingleAsync(sub, eventType, payloadJson, attempt);

                // Persist log
                await repo.AddDeliveryLogAsync(log, default);
                UpdateSubscriptionStats(sub, log);

                if (log.IsSuccess)
                {
                    // Reset consecutive failures on success
                    sub.ConsecutiveFailures = 0;
                    await repo.UpdateAsync(sub, default);
                    await uow.SaveChangesAsync(default);

                    _logger.LogInformation(
                        "Webhook delivered: {SubId} → {Url} ({EventType}) in {LatencyMs}ms",
                        subscriptionId,
                        sub.Url,
                        eventType,
                        Math.Round(log.LatencyMs)
                    );
                    return;
                }

                _logger.LogWarning(
                    "Webhook delivery failed (attempt {Attempt}/{Max}): {SubId} → {Url} = {Status}",
                    attempt,
                    maxAttempts,
                    subscriptionId,
                    sub.Url,
                    log.HttpStatusCode > 0 ? $"HTTP {log.HttpStatusCode}" : log.ErrorMessage
                );
            }

            // All attempts failed — increment consecutive failures
            sub.ConsecutiveFailures++;

            // Auto-disable if threshold exceeded
            if (sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures)
            {
                sub.IsActive = false;
                sub.LastDeliveryStatus = "Auto-disabled";
                _logger.LogError(
                    "Webhook {SubId} auto-disabled after {Failures} consecutive failures",
                    subscriptionId,
                    sub.ConsecutiveFailures
                );
            }

            await repo.UpdateAsync(sub, default);
            await uow.SaveChangesAsync(default);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error in webhook delivery for {SubId}", subscriptionId);
        }
    }

    /// <summary>
    /// Execute a single HTTP POST delivery with HMAC-SHA256 + timestamp signing.
    /// </summary>
    private async Task<WebhookDeliveryLog> DeliverSingleAsync(
        WebhookSubscription sub,
        string eventType,
        string payloadJson,
        int attemptNumber
    )
    {
        var deliveryId = Guid.NewGuid();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // S0.10: SSRF Protection — validate URL before delivery
        if (!IsAllowedWebhookUrl(sub.Url))
        {
            _logger.LogWarning("Webhook URL blocked by SSRF protection: {Url}", sub.Url);
            return new WebhookDeliveryLog
            {
                Id = deliveryId,
                SubscriptionId = sub.Id,
                EventType = eventType,
                AttemptNumber = attemptNumber,
                IsSuccess = false,
                ErrorMessage = "URL blocked: private/internal addresses are not allowed.",
                PayloadJson = payloadJson,
                RequestUrl = sub.Url,
                CreatedAt = DateTime.UtcNow,
            };
        }

        // ─── 1. HMAC-SHA256 signature: sign "{timestamp}.{payload}" ───
        var signatureInput = $"{timestamp}.{payloadJson}";
        var signatureInputBytes = Encoding.UTF8.GetBytes(signatureInput);
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(sub.Secret));
        var hashBytes = hmac.ComputeHash(signatureInputBytes);
        var signature = $"sha256={Convert.ToHexString(hashBytes).ToLowerInvariant()}";

        // ─── 2. Build request ───
        var request = new HttpRequestMessage(HttpMethod.Post, sub.Url)
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-Webhook-Signature", signature);
        request.Headers.Add("X-Webhook-Timestamp", timestamp.ToString());
        request.Headers.Add("X-Webhook-Event", eventType);
        request.Headers.Add("X-Webhook-Delivery", deliveryId.ToString());
        request.Headers.Add("X-Webhook-Id", sub.Id.ToString());
        request.Headers.Add("User-Agent", _brandingSettings.WebhookUserAgent);

        // Capture sent headers for audit (excluding secret)
        var headersJson = JsonSerializer.Serialize(
            new Dictionary<string, string>
            {
                ["X-Webhook-Signature"] = signature,
                ["X-Webhook-Timestamp"] = timestamp.ToString(),
                ["X-Webhook-Event"] = eventType,
                ["X-Webhook-Delivery"] = deliveryId.ToString(),
                ["X-Webhook-Id"] = sub.Id.ToString(),
            },
            JsonOptions
        );

        // ─── 3. Send with 30s timeout ───
        var sw = Stopwatch.StartNew();
        try
        {
            var client = _httpClientFactory.CreateClient("WebhookDelivery");
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var response = await client.SendAsync(request, cts.Token);
            sw.Stop();

            var responseBody = await response.Content.ReadAsStringAsync();
            if (responseBody.Length > 2048)
                responseBody = responseBody[..2048];

            return new WebhookDeliveryLog
            {
                Id = deliveryId,
                SubscriptionId = sub.Id,
                EventType = eventType,
                PayloadJson = payloadJson,
                RequestUrl = sub.Url,
                RequestHeaders = headersJson,
                HttpStatusCode = (int)response.StatusCode,
                ResponseBody = responseBody,
                AttemptNumber = attemptNumber,
                LatencyMs = sw.Elapsed.TotalMilliseconds,
                IsSuccess = response.IsSuccessStatusCode,
                CreatedAt = DateTime.UtcNow,
            };
        }
        catch (TaskCanceledException)
        {
            sw.Stop();
            return new WebhookDeliveryLog
            {
                Id = deliveryId,
                SubscriptionId = sub.Id,
                EventType = eventType,
                PayloadJson = payloadJson,
                RequestUrl = sub.Url,
                RequestHeaders = headersJson,
                HttpStatusCode = 0,
                ErrorMessage = "Request timed out (30s)",
                AttemptNumber = attemptNumber,
                LatencyMs = sw.Elapsed.TotalMilliseconds,
                IsSuccess = false,
                CreatedAt = DateTime.UtcNow,
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new WebhookDeliveryLog
            {
                Id = deliveryId,
                SubscriptionId = sub.Id,
                EventType = eventType,
                PayloadJson = payloadJson,
                RequestUrl = sub.Url,
                RequestHeaders = headersJson,
                HttpStatusCode = 0,
                ErrorMessage = ex.Message,
                AttemptNumber = attemptNumber,
                LatencyMs = sw.Elapsed.TotalMilliseconds,
                IsSuccess = false,
                CreatedAt = DateTime.UtcNow,
            };
        }
    }

    /// <summary>
    /// Update subscription statistics after a delivery attempt.
    /// </summary>
    private static void UpdateSubscriptionStats(WebhookSubscription sub, WebhookDeliveryLog log)
    {
        sub.TotalDeliveries++;
        sub.LastDeliveryAt = log.CreatedAt;

        if (log.IsSuccess)
        {
            sub.SuccessfulDeliveries++;
            sub.LastDeliveryStatus = $"{log.HttpStatusCode} OK";
        }
        else
        {
            sub.FailedDeliveries++;
            sub.LastDeliveryStatus =
                log.HttpStatusCode > 0
                    ? $"HTTP {log.HttpStatusCode}"
                    : log.ErrorMessage ?? "Unknown error";
        }
    }

    /// <summary>
    /// S0.10: SSRF protection — blocks private/internal URLs.
    /// Prevents webhook URLs from targeting internal infrastructure
    /// (e.g., http://169.254.169.254/latest/meta-data/ on AWS).
    /// </summary>
    private static bool IsAllowedWebhookUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        // Only HTTPS allowed for webhook targets
        if (uri.Scheme != "https")
            return false;

        var host = uri.Host.ToLowerInvariant();

        // Block obvious internal hostnames
        if (host is "localhost" or "127.0.0.1" or "::1" or "0.0.0.0")
            return false;

        // Resolve hostname and check IP ranges
        try
        {
            var addresses = System.Net.Dns.GetHostAddresses(host);
            foreach (var ip in addresses)
            {
                var bytes = ip.GetAddressBytes();
                if (
                    ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                    && bytes.Length == 4
                )
                {
                    // Block private ranges: 10.x.x.x, 172.16-31.x.x, 192.168.x.x
                    if (bytes[0] == 10)
                        return false;
                    if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                        return false;
                    if (bytes[0] == 192 && bytes[1] == 168)
                        return false;
                    // Block loopback: 127.x.x.x
                    if (bytes[0] == 127)
                        return false;
                    // Block link-local: 169.254.x.x (AWS/cloud metadata)
                    if (bytes[0] == 169 && bytes[1] == 254)
                        return false;
                    // Block 0.x.x.x
                    if (bytes[0] == 0)
                        return false;
                }
                else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
                {
                    // Block IPv6 loopback and link-local
                    if (System.Net.IPAddress.IsLoopback(ip))
                        return false;
                    if (ip.IsIPv6LinkLocal)
                        return false;
                }
            }
        }
        catch
        {
            // DNS resolution failed — block
            return false;
        }

        return true;
    }
}
