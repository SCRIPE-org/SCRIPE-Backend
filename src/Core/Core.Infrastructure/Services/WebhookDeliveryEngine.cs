using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks;
using Core.Application.Settings;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Security;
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
public sealed partial class WebhookDeliveryEngine : IWebhookDeliveryEngine
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookDeliveryEngine> _logger;
    private readonly BrandingSettings _brandingSettings;
    private readonly IWebhookSecretProtector? _secretProtector;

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
    private const int MaxResponseBodyChars = 2_048;
    private static readonly TimeSpan MinRetryAfterDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxRetryAfterDelay = TimeSpan.FromMinutes(30);

    public WebhookDeliveryEngine(
        IHttpClientFactory httpClientFactory,
        ILogger<WebhookDeliveryEngine> logger,
        IOptions<BrandingSettings> brandingSettings,
        IWebhookSecretProtector? secretProtector = null
    )
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _brandingSettings = brandingSettings.Value;
        _secretProtector = secretProtector;
    }

    /// <inheritdoc />
    public async Task<WebhookDeliveryLog> DeliverAsync(
        WebhookSubscription subscription,
        string eventType,
        string payloadJson,
        Guid eventDeliveryId,
        int attemptNumber,
        Guid? eventTenantId,
        CancellationToken ct = default
    )
    {
        var logId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;
        var timestamp = new DateTimeOffset(utcNow).ToUnixTimeSeconds();

        // NFR-02: Payload size guard (always produces valid JSON <= MaxPayloadSizeBytes)
        if (Encoding.UTF8.GetByteCount(payloadJson) > MaxPayloadSizeBytes)
        {
            payloadJson = TruncatePayload(payloadJson);
        }

        // SSRF protection — block private/internal URLs without logging query parameters/secrets
        if (!await IsAllowedWebhookUrlAsync(subscription.Url, ct))
        {
            _logger.LogWarning(
                "Webhook URL blocked by SSRF protection for host {Host}",
                GetSafeHost(subscription.Url)
            );
            return CreateLog(
                logId,
                subscription.Id,
                subscription.TenantId,
                eventDeliveryId,
                eventType,
                payloadJson,
                subscription.Url,
                null,
                0,
                null,
                attemptNumber,
                0,
                false,
                "URL blocked: private/internal addresses are not allowed.",
                DeliveryStatus.Pending,
                eventTenantId
            );
        }

        // ─── 1. HMAC-SHA256 signature: sign "{timestamp}.{payload}" ───
        if (
            !TryResolveSigningSecret(
                subscription.Secret,
                subscription.TenantId,
                out var activeSecret
            )
        )
        {
            _logger.LogError(
                "Webhook signing secret could not be verified or decrypted for subscription {SubscriptionId}.",
                subscription.Id
            );
            return CreateLog(
                logId,
                subscription.Id,
                subscription.TenantId,
                eventDeliveryId,
                eventType,
                payloadJson,
                subscription.Url,
                null,
                0,
                null,
                attemptNumber,
                0,
                false,
                "Signing secret unavailable or failed custody verification.",
                DeliveryStatus.Pending,
                eventTenantId
            );
        }

        var signatureInput = $"{timestamp}.{payloadJson}";
        var signatureInputBytes = Encoding.UTF8.GetBytes(signatureInput);
        var currentHex = ComputeHmacSha256Hex(activeSecret, signatureInputBytes);
        var signature = $"sha256={currentHex}";

        if (
            !string.IsNullOrEmpty(subscription.PreviousSecret)
            && subscription.PreviousSecretExpiresAt.HasValue
            && subscription.PreviousSecretExpiresAt.Value > utcNow
            && TryResolveSigningSecret(
                subscription.PreviousSecret,
                subscription.TenantId,
                out var previousSecret
            )
            && !string.Equals(previousSecret, activeSecret, StringComparison.Ordinal)
        )
        {
            var previousHex = ComputeHmacSha256Hex(previousSecret, signatureInputBytes);
            signature = $"{signature},sha256={previousHex}";
        }

        var timestampText = timestamp.ToString(CultureInfo.InvariantCulture);
        var attemptText = attemptNumber.ToString(CultureInfo.InvariantCulture);

        // ─── 2. Build request ───
        using var request = new HttpRequestMessage(HttpMethod.Post, subscription.Url)
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-Webhook-Signature", signature);
        request.Headers.Add("X-Webhook-Timestamp", timestampText);
        request.Headers.Add("X-Webhook-Event", eventType);
        // NFR-04: Same EventDeliveryId for all retries — enables receiver dedup
        request.Headers.Add("X-Webhook-Delivery", eventDeliveryId.ToString());
        request.Headers.Add("X-Webhook-Attempt", attemptText);
        request.Headers.Add("X-Webhook-Id", subscription.Id.ToString());
        request.Headers.Add("User-Agent", _brandingSettings.WebhookUserAgent);

        // Capture sent headers for audit (excluding signing key material)
        var headersJson = JsonSerializer.Serialize(
            new Dictionary<string, string>
            {
                ["X-Webhook-Signature"] = signature,
                ["X-Webhook-Timestamp"] = timestampText,
                ["X-Webhook-Event"] = eventType,
                ["X-Webhook-Delivery"] = eventDeliveryId.ToString(),
                ["X-Webhook-Attempt"] = attemptText,
                ["X-Webhook-Id"] = subscription.Id.ToString(),
            },
            JsonOptions
        );

        // ─── 3. Send with per-subscription bounded timeout (1..60s) ───
        var timeoutSeconds = Math.Clamp(
            subscription.TimeoutSeconds,
            WebhookSubscriptionPolicy.MinTimeoutSeconds,
            WebhookSubscriptionPolicy.MaxTimeoutSeconds
        );
        var sw = Stopwatch.StartNew();
        try
        {
            var client = _httpClientFactory.CreateClient("WebhookDelivery");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cts.Token
            );
            var responseBody = await ReadResponseBodyPreviewAsync(response.Content, cts.Token);
            sw.Stop();

            var deliveryLog = CreateLog(
                logId,
                subscription.Id,
                subscription.TenantId,
                eventDeliveryId,
                eventType,
                payloadJson,
                subscription.Url,
                headersJson,
                (int)response.StatusCode,
                responseBody,
                attemptNumber,
                sw.Elapsed.TotalMilliseconds,
                response.IsSuccessStatusCode,
                null,
                DeliveryStatus.Pending,
                eventTenantId
            );

            if ((int)response.StatusCode == 429)
            {
                var retryAfterDelay = ParseRetryAfterDelay(response.Headers, DateTime.UtcNow);
                if (retryAfterDelay.HasValue)
                {
                    deliveryLog.RetryAfterHint = retryAfterDelay.Value;
                    deliveryLog.NextRetryAt = DateTime.UtcNow + retryAfterDelay.Value;
                }
            }

            return deliveryLog;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            sw.Stop();
            return CreateLog(
                logId,
                subscription.Id,
                subscription.TenantId,
                eventDeliveryId,
                eventType,
                payloadJson,
                subscription.Url,
                headersJson,
                0,
                null,
                attemptNumber,
                sw.Elapsed.TotalMilliseconds,
                false,
                $"Request timed out ({timeoutSeconds}s)",
                DeliveryStatus.Pending,
                eventTenantId
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sw.Stop();
            var errorMessage = FormatDeliveryExceptionMessage(ex, subscription.Url);

            return CreateLog(
                logId,
                subscription.Id,
                subscription.TenantId,
                eventDeliveryId,
                eventType,
                payloadJson,
                subscription.Url,
                headersJson,
                0,
                null,
                attemptNumber,
                sw.Elapsed.TotalMilliseconds,
                false,
                errorMessage,
                DeliveryStatus.Pending,
                eventTenantId
            );
        }
    }

    // ─── Helpers ──────────────────────────────────────────────────────

    private static WebhookDeliveryLog CreateLog(
        Guid id,
        Guid subscriptionId,
        Guid? tenantId,
        Guid eventDeliveryId,
        string eventType,
        string payloadJson,
        string requestUrl,
        string? requestHeaders,
        int httpStatusCode,
        string? responseBody,
        int attemptNumber,
        double latencyMs,
        bool isSuccess,
        string? errorMessage,
        DeliveryStatus status,
        Guid? eventTenantId
    )
    {
        return new WebhookDeliveryLog
        {
            Id = id,
            SubscriptionId = subscriptionId,
            TenantId = tenantId,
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
    /// Truncates <paramref name="payloadJson"/> while strictly guaranteeing valid JSON at or below
    /// <see cref="MaxPayloadSizeBytes"/> UTF-8 bytes.
    /// </summary>
    internal static string TruncatePayload(string payloadJson)
    {
        var originalBytes = Encoding.UTF8.GetByteCount(payloadJson);
        if (originalBytes <= MaxPayloadSizeBytes)
        {
            return payloadJson;
        }

        string[] priorityScalarKeys =
        [
            "event",
            "timestamp",
            "tenantId",
            "actorId",
            "actorTenantId",
            "resultId",
        ];

        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                var truncatedObj = new JsonObject
                {
                    ["payload_truncated"] = true,
                    ["original_size_bytes"] = originalBytes,
                };

                foreach (var key in priorityScalarKeys)
                {
                    if (!doc.RootElement.TryGetProperty(key, out var val))
                    {
                        continue;
                    }

                    if (
                        val.ValueKind
                        is JsonValueKind.String
                            or JsonValueKind.Number
                            or JsonValueKind.True
                            or JsonValueKind.False
                            or JsonValueKind.Null
                    )
                    {
                        var clone = JsonNode.Parse(val.GetRawText());
                        if (
                            clone is JsonValue jv
                            && jv.TryGetValue<string>(out var str)
                            && str.Length > 512
                        )
                        {
                            clone = JsonValue.Create(str[..512]);
                        }

                        truncatedObj[key] = clone;
                    }
                }

                var currentJson = truncatedObj.ToJsonString(JsonOptions);
                if (Encoding.UTF8.GetByteCount(currentJson) > MaxPayloadSizeBytes)
                {
                    return SerializeCompactTruncationEnvelope(originalBytes);
                }

                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (truncatedObj.ContainsKey(prop.Name))
                    {
                        continue;
                    }

                    var candidateNode = JsonNode.Parse(prop.Value.GetRawText());
                    truncatedObj[prop.Name] = candidateNode;
                    var candidateJson = truncatedObj.ToJsonString(JsonOptions);

                    if (Encoding.UTF8.GetByteCount(candidateJson) <= MaxPayloadSizeBytes)
                    {
                        currentJson = candidateJson;
                    }
                    else
                    {
                        truncatedObj.Remove(prop.Name);
                    }
                }

                return currentJson;
            }
        }
        catch (JsonException)
        {
            // Input was malformed JSON; emit a guaranteed valid JSON envelope.
        }

        return SerializeCompactTruncationEnvelope(originalBytes);
    }

    internal static TimeSpan? ParseRetryAfterDelay(
        HttpResponseHeaders headers,
        DateTime utcNow
    )
    {
        var retryAfter = headers.RetryAfter;
        if (retryAfter is null)
        {
            return null;
        }

        TimeSpan? candidate = null;
        if (retryAfter.Delta.HasValue)
        {
            candidate = retryAfter.Delta.Value;
        }
        else if (retryAfter.Date.HasValue)
        {
            candidate = retryAfter.Date.Value.UtcDateTime - utcNow;
        }

        if (!candidate.HasValue)
        {
            return null;
        }

        var clampedTicks = Math.Clamp(
            candidate.Value.Ticks,
            MinRetryAfterDelay.Ticks,
            MaxRetryAfterDelay.Ticks
        );
        return TimeSpan.FromTicks(clampedTicks);
    }

    private static string SerializeCompactTruncationEnvelope(int originalBytes) =>
        JsonSerializer.Serialize(
            new { payload_truncated = true, original_size_bytes = originalBytes },
            JsonOptions
        );

    private bool TryResolveSigningSecret(
        string? storedSecret,
        Guid? tenantId,
        out string plaintextSecret
    )
    {
        if (string.IsNullOrWhiteSpace(storedSecret))
        {
            plaintextSecret = string.Empty;
            return false;
        }

        if (_secretProtector is not null)
        {
            if (_secretProtector.TryUnprotect(storedSecret, tenantId, out var unprotected))
            {
                plaintextSecret = unprotected;
                return true;
            }

            plaintextSecret = string.Empty;
            return false;
        }

        // Without a secret protector, fail closed on ciphertext ("enc:") and accept only 64-hex legacy secrets.
        if (
            storedSecret.StartsWith("enc:", StringComparison.Ordinal)
            || !AesGcmWebhookSecretProtector.IsSixtyFourCharHex(storedSecret)
        )
        {
            plaintextSecret = string.Empty;
            return false;
        }

        plaintextSecret = storedSecret;
        return true;
    }

    private static string ComputeHmacSha256Hex(string secret, byte[] messageBytes)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            var hash = HMACSHA256.HashData(keyBytes, messageBytes);
            return Convert.ToHexStringLower(hash);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyBytes);
        }
    }

    internal static string GetSafeHost(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
            ? uri.Host
            : "invalid-host";

    internal static string SanitizeErrorText(string? message, string? subscriptionUrl)
    {
        var sanitized = string.IsNullOrWhiteSpace(message) ? "Webhook delivery failed." : message;
        if (!string.IsNullOrWhiteSpace(subscriptionUrl))
        {
            var safeHost = GetSafeHost(subscriptionUrl);
            sanitized = sanitized.Replace(
                subscriptionUrl,
                safeHost,
                StringComparison.OrdinalIgnoreCase
            );

            if (Uri.TryCreate(subscriptionUrl, UriKind.Absolute, out var subUri))
            {
                if (!string.IsNullOrEmpty(subUri.Query))
                {
                    sanitized = sanitized.Replace(
                        subUri.Query,
                        string.Empty,
                        StringComparison.OrdinalIgnoreCase
                    );
                }

                if (!string.IsNullOrEmpty(subUri.UserInfo))
                {
                    sanitized = sanitized.Replace(
                        subUri.UserInfo,
                        "[redacted]",
                        StringComparison.OrdinalIgnoreCase
                    );
                }
            }
        }

        sanitized = HttpUrlPattern().Replace(sanitized, static m => GetSafeHost(m.Value));
        const int maxErrorLength = 2_000;
        return sanitized.Length > maxErrorLength ? sanitized[..maxErrorLength] : sanitized;
    }

    private static string FormatDeliveryExceptionMessage(Exception ex, string? subscriptionUrl)
    {
        for (Exception? cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (
                cur.Message.Contains("blocked by SSRF policy", StringComparison.OrdinalIgnoreCase)
            )
            {
                return "URL blocked: private/internal addresses are not allowed.";
            }
        }

        return SanitizeErrorText(ex.Message, subscriptionUrl);
    }

    [GeneratedRegex(@"https?://[^\s'""<>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HttpUrlPattern();

    /// <summary>
    /// Hostnames that map to cloud metadata services.
    /// Kept synchronized via <see cref="WebhookUrlPolicy.AlwaysBlockedHosts"/>.
    /// </summary>
    private static async Task<bool> IsAllowedWebhookUrlAsync(string url, CancellationToken ct)
    {
        if (!WebhookUrlPolicy.TryValidate(url, out var uri) || uri is null)
            return false;

        var host = uri.Host.ToLowerInvariant();

        try
        {
            // BUG-07 fix: use async DNS resolution bound to the caller's cancellation token
            var addresses = await System.Net.Dns.GetHostAddressesAsync(host, ct);
            if (addresses.Length == 0 || addresses.Any(IsPrivateOrReservedIp))
                return false;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Checks if an IP address is private or reserved.
    /// Delegates to <see cref="PrivateNetworkIpPolicy.IsPrivateOrReservedIp"/>.
    /// </summary>
    public static bool IsPrivateOrReservedIp(System.Net.IPAddress ip) =>
        PrivateNetworkIpPolicy.IsPrivateOrReservedIp(ip);

    private static async Task<string> ReadResponseBodyPreviewAsync(
        HttpContent content,
        CancellationToken ct
    )
    {
        await using var stream = await content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 1024,
            leaveOpen: true
        );

        // Read one extra character to detect truncation without buffering an untrusted
        // response body into memory. ResponseHeadersRead keeps HttpClient from pre-buffering it.
        var preview = new char[MaxResponseBodyChars + 1];
        var length = 0;
        while (length < preview.Length)
        {
            var read = await reader.ReadAsync(
                preview.AsMemory(length, preview.Length - length),
                ct
            );
            if (read == 0)
                break;
            length += read;
        }

        return new string(preview, 0, Math.Min(length, MaxResponseBodyChars));
    }
}
