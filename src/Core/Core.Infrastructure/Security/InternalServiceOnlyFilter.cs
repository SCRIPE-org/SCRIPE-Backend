using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Security;

/// <summary>
/// Action filter that secures internal cross-module endpoints (decorated with [InternalServiceOnly]).
/// Implements HMAC-SHA256 request signing with a canonical request string — matching the same
/// pattern used by AWS Signature V4, Stripe webhook signing, and Azure internal service authentication.
///
/// Security design (defense-in-depth — application-level):
///   1. Network layer (primary): Services must run inside a private VPC/Kubernetes namespace.
///      Only the API Gateway is internet-facing. Internal services must NOT be publicly reachable.
///   2. Application layer (this filter): HMAC signed canonical-request validation.
///      Provides cryptographic proof that:
///        a) The caller holds the shared secret (Security:InternalApiKey).
///        b) The request targets the exact HTTP method + path it was signed for (no cross-endpoint replay).
///        c) The request was signed within the last ±5 minutes (no stale replay).
///        d) The nonce is unique per request (no identical-timestamp pre-computation).
///
/// Canonical string format (same principle as AWS SigV4):
///   "{METHOD}\n{PATH}\n{NONCE}\n{TIMESTAMP}"
///   Example: "GET\n/api/internal/permissions\nabc123\n2026-06-30T12:00:00.0000000+00:00"
///   Signed:  HMAC-SHA256(secret, canonical) → Base64
///
/// Wire headers:
///   X-Internal-Key   — Base64(HMAC-SHA256(secret, canonical))
///   X-Internal-Ts    — UTC ISO 8601 round-trip timestamp (DateTimeOffset "O" format)
///   X-Internal-Nonce — Random GUID (prevents pre-computation even at the same timestamp)
///
/// Monolith mode: this filter is unreachable — all internal calls are in-process via DI.
/// Zero overhead in monolith mode.
///
/// Production hardening:
///   - Store Security:InternalApiKey in HashiCorp Vault / Azure Key Vault.
///   - Rotate every 30–90 days; the filter reads from IConfiguration so rotation is hot-reload safe.
///   - For the highest possible assurance: layer mTLS on top via a Service Mesh (Istio/Linkerd).
/// </summary>
public sealed class InternalServiceOnlyFilter : IAsyncAuthorizationFilter
{
    // Wire header names — shared with InternalServiceRequestSigner (client side)
    public const string HmacHeader = "X-Internal-Key";
    public const string TimestampHeader = "X-Internal-Ts";
    public const string NonceHeader = "X-Internal-Nonce";

    // Maximum clock skew allowed between caller and receiver (industry standard: 5 minutes)
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan NonceTtl = TimeSpan.FromMinutes(10);

    // IConfiguration key for the shared HMAC secret
    public const string InternalApiKeyConfigPath = "Security:InternalApiKey";

    private readonly ILogger<InternalServiceOnlyFilter> _logger;
    private readonly ICacheService? _cache;

    public InternalServiceOnlyFilter(
        ILogger<InternalServiceOnlyFilter> logger,
        ICacheService? cache = null
    )
    {
        _logger = logger;
        _cache = cache;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        // Only apply to endpoints decorated with [InternalServiceOnly]
        var hasAttribute = context.ActionDescriptor.EndpointMetadata.Any(em =>
            em is InternalServiceOnlyAttribute
        );

        if (!hasAttribute)
        {
            return;
        }

        var configuration =
            context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        string sharedSecret;
        try
        {
            sharedSecret = InternalApiKeyProvider.Resolve(configuration);
        }
        catch (InvalidOperationException ex)
        {
            // Fail closed: never accept internal calls signed with a missing or publicly known key.
            _logger.LogError(ex, "Internal API key misconfigured; rejecting internal request.");
            Reject(context, "Internal service authentication is not available.");
            return;
        }

        // Extract all three required headers
        if (
            !context.HttpContext.Request.Headers.TryGetValue(HmacHeader, out var providedHmac)
            || !context.HttpContext.Request.Headers.TryGetValue(TimestampHeader, out var providedTs)
            || !context.HttpContext.Request.Headers.TryGetValue(NonceHeader, out var providedNonce)
        )
        {
            Reject(
                context,
                "Missing required internal security headers (X-Internal-Key, X-Internal-Ts, X-Internal-Nonce)."
            );
            return;
        }

        // 1. Validate timestamp — prevents stale replay attacks (window: ±5 minutes)
        if (!DateTimeOffset.TryParse(providedTs, out var requestTime))
        {
            Reject(context, "Invalid timestamp format in X-Internal-Ts header.");
            return;
        }

        var skew = DateTimeOffset.UtcNow - requestTime;
        if (skew.Duration() > MaxClockSkew)
        {
            _logger.LogWarning(
                "Internal request rejected: clock skew {Skew:g} exceeded ±{Max:g}. Source={Source} Path={Path}",
                skew,
                MaxClockSkew,
                context.HttpContext.Connection.RemoteIpAddress,
                context.HttpContext.Request.Path
            );
            Reject(
                context,
                "Request timestamp is outside the acceptable window. Possible replay attack."
            );
            return;
        }

        // 2. Build canonical string: METHOD + PATH_AND_QUERY + BODY_SHA256 + NONCE + TIMESTAMP
        var method = context.HttpContext.Request.Method.ToUpperInvariant();
        var pathAndQuery =
            (context.HttpContext.Request.Path.Value ?? "/")
            + (context.HttpContext.Request.QueryString.Value ?? string.Empty);
        var bodySha256 = await ComputeBodySha256Async(
            context.HttpContext.Request,
            context.HttpContext.RequestAborted
        );
        var canonical = BuildCanonical(
            method,
            pathAndQuery,
            bodySha256,
            providedNonce!,
            providedTs!
        );

        // 3. Compute expected HMAC and compare using constant-time equality (prevents timing attacks)
        var expectedHmac = ComputeHmac(sharedSecret!, canonical);

        if (
            !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(providedHmac!),
                Encoding.UTF8.GetBytes(expectedHmac)
            )
        )
        {
            _logger.LogWarning(
                "Internal request rejected: HMAC mismatch. Source={Source} Method={Method} Path={Path}",
                context.HttpContext.Connection.RemoteIpAddress,
                method,
                pathAndQuery
            );
            Reject(context, "Invalid internal request signature.");
            return;
        }

        // 4. Atomically claim single-use nonce to defeat intra-window replay attacks
        var nonce = providedNonce.ToString();
        if (string.IsNullOrWhiteSpace(nonce))
        {
            Reject(context, "Missing internal request nonce.");
            return;
        }

        var cache = _cache ?? context.HttpContext.RequestServices.GetService<ICacheService>();
        if (cache is null)
        {
            _logger.LogError("ICacheService is not registered; rejecting internal request.");
            Reject(context, "Internal replay protection cache is unavailable.");
            return;
        }

        var claimed = await cache.TryAddAsync(
            $"internal-nonce:{nonce}",
            "1",
            NonceTtl,
            context.HttpContext.RequestAborted
        );
        if (!claimed)
        {
            _logger.LogWarning(
                "Internal request rejected: replayed nonce. Source={Source} Method={Method} Path={Path}",
                context.HttpContext.Connection.RemoteIpAddress,
                method,
                pathAndQuery
            );
            Reject(context, "Internal request nonce has already been used.");
            return;
        }

        // Signature valid and nonce claimed — request is authenticated as an internal service call
    }

    /// <summary>
    /// Builds the canonical string to sign, in the same spirit as AWS Signature V4.
    /// Format: "METHOD\nPATH_AND_QUERY\nBODY_SHA256\nNONCE\nTIMESTAMP"
    /// </summary>
    internal static string BuildCanonical(
        string method,
        string pathAndQuery,
        string bodySha256,
        string nonce,
        string timestamp
    ) => $"{method}\n{pathAndQuery}\n{bodySha256}\n{nonce}\n{timestamp}";

    private static async Task<string> ComputeBodySha256Async(
        HttpRequest request,
        CancellationToken ct
    )
    {
        request.EnableBuffering();
        if (request.Body.CanSeek)
        {
            request.Body.Position = 0;
        }

        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(buffer.AsMemory(), ct)) > 0)
        {
            sha256.AppendData(buffer, 0, read);
        }

        if (request.Body.CanSeek)
        {
            request.Body.Position = 0;
        }

        return Convert.ToHexString(sha256.GetHashAndReset()).ToLowerInvariant();
    }

    private static string ComputeHmac(string secret, string message)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var messageBytes = Encoding.UTF8.GetBytes(message);
        return Convert.ToBase64String(HMACSHA256.HashData(keyBytes, messageBytes));
    }

    private static void Reject(AuthorizationFilterContext context, string reason)
    {
        context.Result = new ObjectResult(new { error = reason }) { StatusCode = 401 };
    }
}
