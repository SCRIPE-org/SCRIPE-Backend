using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks;
using Core.Application.Settings;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Low-level HTTP delivery engine for webhooks.
/// Executes a single HTTP POST with HMAC-SHA256 signing and SSRF protection.
///
/// This is shared by:
///   - WebhookService (first attempt, synchronous)
///   - WebhookRetryJob (retry attempts, background)
///
/// Does NOT persist the log or manage state transitions — that's the caller's responsibility.
/// </summary>
public sealed class WebhookDeliveryEngine : IWebhookDeliveryEngine
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookDeliveryEngine> _logger;
    private readonly BrandingSettings _brandingSettings;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    /// <summary>
    /// Maximum payload size in bytes (64KB).
    /// Payloads exceeding this are truncated with a "payload_truncated" flag.
    /// </summary>
    private const int MaxPayloadSizeBytes = 65_536;

    public WebhookDeliveryEngine(
        IHttpClientFactory httpClientFactory,
        ILogger<WebhookDeliveryEngine> logger,
        IOptions<BrandingSettings> brandingSettings
    )
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _brandingSettings = brandingSettings.Value;
    }

    /// <inheritdoc />
    public async Task<WebhookDeliveryLog> DeliverAsync(
        WebhookSubscription subscription,
        string eventType,
        string payloadJson,
        Guid eventDeliveryId,
        int attemptNumber,
        Guid? eventTenantId,
        CancellationToken ct = default)
    {
        var logId = Guid.NewGuid();
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // NFR-02: Payload size guard
        if (Encoding.UTF8.GetByteCount(payloadJson) > MaxPayloadSizeBytes)
        {
            payloadJson = TruncatePayload(payloadJson);
        }

        // SSRF protection — block private/internal URLs
        if (!await IsAllowedWebhookUrlAsync(subscription.Url))
        {
            _logger.LogWarning("Webhook URL blocked by SSRF protection: {Url}", subscription.Url);
            return CreateLog(logId, subscription.Id, eventDeliveryId, eventType, payloadJson,
                subscription.Url, null, 0, null, attemptNumber, 0,
                false, "URL blocked: private/internal addresses are not allowed.",
                DeliveryStatus.Pending, eventTenantId);
        }

        // ─── 1. HMAC-SHA256 signature: sign "{timestamp}.{payload}" ───
        var signatureInput = $"{timestamp}.{payloadJson}";
        var signatureInputBytes = Encoding.UTF8.GetBytes(signatureInput);
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(subscription.Secret));
        var hashBytes = hmac.ComputeHash(signatureInputBytes);
        var signature = $"sha256={Convert.ToHexString(hashBytes).ToLowerInvariant()}";

        // ─── 2. Build request ───
        var request = new HttpRequestMessage(HttpMethod.Post, subscription.Url)
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-Webhook-Signature", signature);
        request.Headers.Add("X-Webhook-Timestamp", timestamp.ToString());
        request.Headers.Add("X-Webhook-Event", eventType);
        // NFR-04: Same EventDeliveryId for all retries — enables receiver dedup
        request.Headers.Add("X-Webhook-Delivery", eventDeliveryId.ToString());
        request.Headers.Add("X-Webhook-Attempt", attemptNumber.ToString());
        request.Headers.Add("X-Webhook-Id", subscription.Id.ToString());
        request.Headers.Add("User-Agent", _brandingSettings.WebhookUserAgent);

        // Capture sent headers for audit (excluding secret)
        var headersJson = JsonSerializer.Serialize(
            new Dictionary<string, string>
            {
                ["X-Webhook-Signature"] = signature,
                ["X-Webhook-Timestamp"] = timestamp.ToString(),
                ["X-Webhook-Event"] = eventType,
                ["X-Webhook-Delivery"] = eventDeliveryId.ToString(),
                ["X-Webhook-Attempt"] = attemptNumber.ToString(),
                ["X-Webhook-Id"] = subscription.Id.ToString(),
            },
            JsonOptions
        );

        // ─── 3. Send with 30s timeout ───
        var sw = Stopwatch.StartNew();
        try
        {
            var client = _httpClientFactory.CreateClient("WebhookDelivery");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(30));
            var response = await client.SendAsync(request, cts.Token);
            sw.Stop();

            var responseBody = await response.Content.ReadAsStringAsync(ct);
            if (responseBody.Length > 2048)
                responseBody = responseBody[..2048];

            return CreateLog(logId, subscription.Id, eventDeliveryId, eventType, payloadJson,
                subscription.Url, headersJson, (int)response.StatusCode, responseBody,
                attemptNumber, sw.Elapsed.TotalMilliseconds, response.IsSuccessStatusCode,
                null, DeliveryStatus.Pending, eventTenantId);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return CreateLog(logId, subscription.Id, eventDeliveryId, eventType, payloadJson,
                subscription.Url, headersJson, 0, null, attemptNumber,
                sw.Elapsed.TotalMilliseconds, false, "Request timed out (30s)",
                DeliveryStatus.Pending, eventTenantId);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return CreateLog(logId, subscription.Id, eventDeliveryId, eventType, payloadJson,
                subscription.Url, headersJson, 0, null, attemptNumber,
                sw.Elapsed.TotalMilliseconds, false, ex.Message,
                DeliveryStatus.Pending, eventTenantId);
        }
    }

    // ─── Helpers ──────────────────────────────────────────────────────

    private static WebhookDeliveryLog CreateLog(
        Guid id, Guid subscriptionId, Guid eventDeliveryId, string eventType,
        string payloadJson, string requestUrl, string? requestHeaders,
        int httpStatusCode, string? responseBody, int attemptNumber,
        double latencyMs, bool isSuccess, string? errorMessage,
        DeliveryStatus status, Guid? eventTenantId)
    {
        return new WebhookDeliveryLog
        {
            Id = id,
            SubscriptionId = subscriptionId,
            EventDeliveryId = eventDeliveryId,
            EventTenantId = eventTenantId,
            EventType = eventType,
            PayloadJson = payloadJson,
            RequestUrl = requestUrl,
            RequestHeaders = requestHeaders,
            HttpStatusCode = httpStatusCode,
            ResponseBody = responseBody,
            AttemptNumber = attemptNumber,
            LatencyMs = latencyMs,
            IsSuccess = isSuccess,
            ErrorMessage = errorMessage,
            Status = status,
            CreatedAt = DateTime.UtcNow,
        };
    }

    /// <summary>
    /// Truncate payload to MaxPayloadSizeBytes and add truncation flag.
    /// </summary>
    private static string TruncatePayload(string payloadJson)
    {
        try
        {
            var doc = JsonDocument.Parse(payloadJson);
            var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(payloadJson, JsonOptions)
                       ?? new Dictionary<string, object>();
            dict["payload_truncated"] = true;
            dict["original_size_bytes"] = Encoding.UTF8.GetByteCount(payloadJson);
            var truncated = JsonSerializer.Serialize(dict, JsonOptions);
            // If still too large after adding flag, hard truncate the JSON string
            if (Encoding.UTF8.GetByteCount(truncated) > MaxPayloadSizeBytes)
                truncated = truncated[..Math.Min(truncated.Length, MaxPayloadSizeBytes / 2)];
            return truncated;
        }
        catch
        {
            return payloadJson[..Math.Min(payloadJson.Length, MaxPayloadSizeBytes / 2)];
        }
    }

    /// <summary>
    /// Hostnames that map to cloud metadata services.
    /// These may not resolve to link-local IPs on all cloud providers.
    /// </summary>
    private static readonly HashSet<string> BlockedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "metadata.google.internal",
        "metadata.goog",
        "kubernetes.default.svc",
        "kubernetes.default.svc.cluster.local",
    };

    /// <summary>
    /// SSRF protection — blocks private/internal URLs.
    /// Scheme + always-blocked-host check delegates to <see cref="WebhookUrlPolicy"/> — the
    /// same structural rule the creation/update validators enforce — so this, the strictest
    /// and most-authoritative check (it decides whether delivery actually happens), stays the
    /// single source of truth those two agree with, instead of three independently-drifting
    /// copies of "what's a valid webhook URL."
    /// Uses async DNS resolution (BUG-07 fix) + cloud metadata hostname blocklist for the
    /// additional, delivery-time-only private-IP check that requires I/O.
    /// </summary>
    private static async Task<bool> IsAllowedWebhookUrlAsync(string url)
    {
        if (!WebhookUrlPolicy.TryValidate(url, out var uri) || uri is null)
            return false;

        var host = uri.Host.ToLowerInvariant();

        // Block cloud metadata endpoints by hostname
        if (BlockedHosts.Contains(host))
            return false;

        try
        {
            // BUG-07 fix: use async DNS resolution
            var addresses = await System.Net.Dns.GetHostAddressesAsync(host);
            foreach (var ip in addresses)
            {
                var bytes = ip.GetAddressBytes();
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && bytes.Length == 4)
                {
                    if (bytes[0] == 10) return false;
                    if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return false;
                    if (bytes[0] == 192 && bytes[1] == 168) return false;
                    if (bytes[0] == 127) return false;
                    if (bytes[0] == 169 && bytes[1] == 254) return false;
                    if (bytes[0] == 0) return false;
                }
                else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
                {
                    if (System.Net.IPAddress.IsLoopback(ip)) return false;
                    if (ip.IsIPv6LinkLocal) return false;
                }
            }
        }
        catch
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Checks if an IP address is private or reserved.
    /// Used both by the pre-flight SSRF check and by the SocketsHttpHandler connect-time validation.
    /// </summary>
    public static bool IsPrivateOrReservedIp(System.Net.IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && bytes.Length == 4)
        {
            if (bytes[0] == 10) return true;   // 10.0.0.0/8
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true; // 172.16.0.0/12
            if (bytes[0] == 192 && bytes[1] == 168) return true; // 192.168.0.0/16
            if (bytes[0] == 127) return true;  // 127.0.0.0/8
            if (bytes[0] == 169 && bytes[1] == 254) return true; // 169.254.0.0/16 (link-local + metadata)
            if (bytes[0] == 0) return true;    // 0.0.0.0/8
        }
        else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            if (System.Net.IPAddress.IsLoopback(ip)) return true;
            if (ip.IsIPv6LinkLocal) return true;
        }
        return false;
    }
}
