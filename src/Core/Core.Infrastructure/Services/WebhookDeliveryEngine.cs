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
    private const int MaxResponseBodyChars = 2_048;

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
        CancellationToken ct = default
    )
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
            return CreateLog(
                logId,
                subscription.Id,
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
        var signatureInput = $"{timestamp}.{payloadJson}";
        var signatureInputBytes = Encoding.UTF8.GetBytes(signatureInput);
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(subscription.Secret));
        var hashBytes = hmac.ComputeHash(signatureInputBytes);
        var signature = $"sha256={Convert.ToHexString(hashBytes).ToLowerInvariant()}";

        // ─── 2. Build request ───
        using var request = new HttpRequestMessage(HttpMethod.Post, subscription.Url)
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
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cts.Token
            );
            var responseBody = await ReadResponseBodyPreviewAsync(response.Content, cts.Token);
            sw.Stop();

            return CreateLog(
                logId,
                subscription.Id,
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
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return CreateLog(
                logId,
                subscription.Id,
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
                "Request timed out (30s)",
                DeliveryStatus.Pending,
                eventTenantId
            );
        }
        catch (Exception ex)
        {
            sw.Stop();
            return CreateLog(
                logId,
                subscription.Id,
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
                ex.Message,
                DeliveryStatus.Pending,
                eventTenantId
            );
        }
    }

    // ─── Helpers ──────────────────────────────────────────────────────

    private static WebhookDeliveryLog CreateLog(
        Guid id,
        Guid subscriptionId,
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
            var dict =
                JsonSerializer.Deserialize<Dictionary<string, object>>(payloadJson, JsonOptions)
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

    private static readonly byte[] Ipv6Ipv4CompatiblePrefix =
        System.Net.IPAddress.IPv6Any.GetAddressBytes();
    private static readonly byte[] Ipv6Nat64WellKnownPrefix = System
        .Net.IPAddress.Parse("64:ff9b::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6Nat64LocalUsePrefix = System
        .Net.IPAddress.Parse("64:ff9b:1::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6TeredoPrefix = System
        .Net.IPAddress.Parse("2001::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6BenchmarkingPrefix = System
        .Net.IPAddress.Parse("2001:2::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6OrchidV1Prefix = System
        .Net.IPAddress.Parse("2001:10::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6SixToFourPrefix = System
        .Net.IPAddress.Parse("2002::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6DiscardOnlyPrefix = System
        .Net.IPAddress.Parse("100::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6DummyPrefix = System
        .Net.IPAddress.Parse("100:0:0:1::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6DocumentationPrefix = System
        .Net.IPAddress.Parse("3fff::")
        .GetAddressBytes();
    private static readonly byte[] Ipv6SegmentRoutingPrefix = System
        .Net.IPAddress.Parse("5f00::")
        .GetAddressBytes();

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
            if (addresses.Length == 0 || addresses.Any(IsPrivateOrReservedIp))
                return false;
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
        // Normalize mapped IPv4 before checking ranges so an IPv4 private target cannot
        // bypass the filter through an IPv6 literal such as ::ffff:127.0.0.1.
        if (ip.IsIPv4MappedToIPv6)
            return IsPrivateOrReservedIp(ip.MapToIPv4());

        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && bytes.Length == 4)
        {
            if (bytes[0] == 10)
                return true; // 10.0.0.0/8
            if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                return true; // 100.64.0.0/10 shared space
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                return true; // 172.16.0.0/12
            if (bytes[0] == 192 && bytes[1] == 168)
                return true; // 192.168.0.0/16
            if (bytes[0] == 192 && bytes[1] == 0 && bytes[2] == 0)
                return true; // 192.0.0.0/24 special purpose
            if (bytes[0] == 192 && bytes[1] == 0 && bytes[2] == 2)
                return true; // 192.0.2.0/24 documentation
            if (bytes[0] == 198 && bytes[1] >= 18 && bytes[1] <= 19)
                return true; // 198.18.0.0/15 benchmarking
            if (bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100)
                return true; // 198.51.100.0/24 documentation
            if (bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113)
                return true; // 203.0.113.0/24 documentation
            if (bytes[0] == 127)
                return true; // 127.0.0.0/8
            if (bytes[0] == 169 && bytes[1] == 254)
                return true; // 169.254.0.0/16 (link-local + metadata)
            if (bytes[0] == 0)
                return true; // 0.0.0.0/8
            if (bytes[0] >= 224)
                return true; // multicast, reserved, and limited broadcast
        }
        else if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            if (
                ip.Equals(System.Net.IPAddress.IPv6Any)
                || System.Net.IPAddress.IsLoopback(ip)
                || ip.IsIPv6LinkLocal
                || ip.IsIPv6SiteLocal
                || ip.IsIPv6UniqueLocal
                || ip.IsIPv6Multicast
            )
                return true;

            // These special-purpose/transition ranges are not ordinary public unicast
            // destinations. Blocking the tunnel and local translation prefixes prevents
            // webhook egress from reaching private IPv4 services through a local 6to4,
            // Teredo, or NAT64 route. For the globally scoped RFC 6052 well-known prefix,
            // inspect the embedded IPv4 instead so DNS64 for a legitimate public target
            // continues to work while private/reserved embedded targets fail closed.
            if (
                HasIpv6Prefix(bytes, Ipv6Ipv4CompatiblePrefix, 96)
                || HasIpv6Prefix(bytes, Ipv6Nat64LocalUsePrefix, 48)
                || HasIpv6Prefix(bytes, Ipv6TeredoPrefix, 32)
                || HasIpv6Prefix(bytes, Ipv6BenchmarkingPrefix, 48)
                || HasIpv6Prefix(bytes, Ipv6OrchidV1Prefix, 28)
                || HasIpv6Prefix(bytes, Ipv6SixToFourPrefix, 16)
                || HasIpv6Prefix(bytes, Ipv6DiscardOnlyPrefix, 64)
                || HasIpv6Prefix(bytes, Ipv6DummyPrefix, 64)
                || HasIpv6Prefix(bytes, Ipv6DocumentationPrefix, 20)
                || HasIpv6Prefix(bytes, Ipv6SegmentRoutingPrefix, 16)
            )
                return true;

            if (
                HasIpv6Prefix(bytes, Ipv6Nat64WellKnownPrefix, 96)
                && IsPrivateOrReservedIp(new System.Net.IPAddress(bytes.AsSpan(12, 4)))
            )
                return true;

            // RFC 3849 documentation range is not a valid public webhook destination.
            if (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0d && bytes[3] == 0xb8)
                return true;
        }
        return false;
    }

    private static bool HasIpv6Prefix(byte[] address, byte[] prefix, int prefixLength)
    {
        var fullBytes = prefixLength / 8;
        if (!address.AsSpan(0, fullBytes).SequenceEqual(prefix.AsSpan(0, fullBytes)))
            return false;

        var remainingBits = prefixLength % 8;
        if (remainingBits == 0)
            return true;

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (address[fullBytes] & mask) == (prefix[fullBytes] & mask);
    }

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
