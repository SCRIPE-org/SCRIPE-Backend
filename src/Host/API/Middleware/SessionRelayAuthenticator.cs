using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Identity.Application.Options;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace API.Middleware;

/// <summary>
/// Verifies HMAC-SHA256 authenticated first-party custom-domain session relay requests
/// (<c>X-Scripe-Session-Relay-{Ts,Nonce,Client-Ip,Sig}</c>) with strict 30-second clock skew
/// enforcement, single-use 60-second atomic nonce replay protection, and fail-closed secret guards
/// (<c>SEC-RELAY-01</c>).
/// </summary>
public sealed partial class SessionRelayAuthenticator
{
    /// <summary>Header carrying Unix epoch seconds timestamp.</summary>
    public const string TimestampHeader = "X-Scripe-Session-Relay-Ts";

    /// <summary>Header carrying a single-use cryptographic request nonce.</summary>
    public const string NonceHeader = "X-Scripe-Session-Relay-Nonce";

    /// <summary>Header carrying the verified originating client IP address.</summary>
    public const string ClientIpHeader = "X-Scripe-Session-Relay-Client-Ip";

    /// <summary>Header carrying lowercase hex HMAC-SHA256 signature over the canonical string.</summary>
    public const string SignatureHeader = "X-Scripe-Session-Relay-Sig";

    /// <summary>Account family of the validated outgoing token, for signed relays only.</summary>
    public const string ResponsePrincipalTypeHeader = "X-Scripe-Relay-Principal-Type";

    /// <summary>Header emitted by <see cref="CookieAuthMiddleware"/> carrying extracted refresh token for S2S relay.</summary>
    public const string ResponseRefreshTokenHeader = "X-Scripe-Relay-Refresh-Token";

    /// <summary>Header emitted by <see cref="CookieAuthMiddleware"/> carrying refresh token lifetime seconds.</summary>
    public const string ResponseRefreshMaxAgeHeader = "X-Scripe-Relay-Refresh-MaxAge";

    /// <summary><see cref="HttpContext.Items"/> key indicating validated session relay identity.</summary>
    public const string AuthenticatedContextKey = "Scripe.SessionRelay.Authenticated";

    private const int MaxSkewSeconds = 30;
    private const int MinimumSecretLength = 32;
    private static readonly TimeSpan NonceTtl = TimeSpan.FromSeconds(60);
    private static readonly SemaphoreSlim FallbackNonceLock = new(1, 1);

    private readonly IOptions<CentralFederationOptions> _federationOptions;
    private readonly ILogger<SessionRelayAuthenticator> _logger;
    private readonly ICacheService? _cache;
    private readonly IDistributedCache? _distributedCache;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="SessionRelayAuthenticator"/>.
    /// </summary>
    public SessionRelayAuthenticator(
        IOptions<CentralFederationOptions> federationOptions,
        ILogger<SessionRelayAuthenticator> logger,
        ICacheService? cache = null,
        IDistributedCache? distributedCache = null,
        TimeProvider? timeProvider = null
    )
    {
        _federationOptions = federationOptions;
        _logger = logger;
        _cache = cache;
        _distributedCache = distributedCache;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Returns <see langword="true"/> if the request carries any <c>X-Scripe-Session-Relay-*</c> header.
    /// </summary>
    public static bool HasAnyRelayHeader(HttpRequest request) =>
        request.Headers.ContainsKey(TimestampHeader)
        || request.Headers.ContainsKey(NonceHeader)
        || request.Headers.ContainsKey(ClientIpHeader)
        || request.Headers.ContainsKey(SignatureHeader);

    /// <summary>
    /// Authenticates an incoming session relay request and consumes its single-use nonce after
    /// verifying signature integrity.
    /// </summary>
    public async Task<SessionRelayValidationOutcome> AuthenticateAsync(
        HttpContext context,
        CancellationToken ct = default
    )
    {
        if (!HasAnyRelayHeader(context.Request))
            return SessionRelayValidationOutcome.NotRelay();

        var federation = _federationOptions.Value;
        if (!federation.Enabled || !federation.EnableCustomDomainFirstPartySessionRelay)
        {
            _logger.LogWarning(
                "SessionRelay: Rejected relay headers for {Path} because session relay flag is disabled.",
                context.Request.Path.Value
            );
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status401Unauthorized,
                "SESSION_RELAY_DISABLED",
                "Session relay authentication is not enabled."
            );
        }

        var secret = federation.SessionRelayHmacSecret?.Trim();
        if (string.IsNullOrEmpty(secret) || secret.Length < MinimumSecretLength)
        {
            _logger.LogError(
                "SessionRelay: Failing closed (503) because SessionRelayHmacSecret is missing or shorter than {MinLength} characters.",
                MinimumSecretLength
            );
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status503ServiceUnavailable,
                "SESSION_RELAY_MISCONFIGURED",
                "Session relay HMAC secret is not configured safely."
            );
        }

        if (
            !TryGetSingleHeader(context.Request, TimestampHeader, out var tsValue)
            || !TryGetSingleHeader(context.Request, NonceHeader, out var nonceValue)
            || !TryGetSingleHeader(context.Request, ClientIpHeader, out var clientIpValue)
            || !TryGetSingleHeader(context.Request, SignatureHeader, out var sigValue)
        )
        {
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status401Unauthorized,
                "SESSION_RELAY_MISSING_HEADERS",
                "Required session relay headers are missing or malformed."
            );
        }

        if (
            !long.TryParse(
                tsValue,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var tsSeconds
            )
            || Math.Abs(_timeProvider.GetUtcNow().ToUnixTimeSeconds() - tsSeconds) > MaxSkewSeconds
        )
        {
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status401Unauthorized,
                "SESSION_RELAY_EXPIRED",
                "Session relay timestamp is invalid or outside the allowed clock skew window."
            );
        }

        if (!IsValidNonce(nonceValue))
        {
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status401Unauthorized,
                "SESSION_RELAY_INVALID_NONCE",
                "Session relay nonce format is invalid."
            );
        }

        if (!IsLowerHex64(sigValue))
        {
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status401Unauthorized,
                "SESSION_RELAY_INVALID_SIGNATURE",
                "Session relay signature format is invalid."
            );
        }

        var bodyBytes = await ReadRequestBodyBytesAsync(context.Request, ct);
        var bodySha256 = Convert.ToHexString(SHA256.HashData(bodyBytes)).ToLowerInvariant();
        var method = context.Request.Method.ToUpperInvariant();
        var path = context.Request.Path.Value ?? "/";
        var canonicalPayload =
            $"{method}\n{path}\n{bodySha256}\n{nonceValue}\n{tsValue}\n{clientIpValue}";

        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var expectedHex = Convert
            .ToHexString(HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(canonicalPayload)))
            .ToLowerInvariant();

        var sigMatches = CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(sigValue),
            Encoding.ASCII.GetBytes(expectedHex)
        );
        if (!sigMatches)
        {
            _logger.LogWarning(
                "SessionRelay: HMAC verification failed for {Method} {Path}.",
                method,
                path
            );
            return SessionRelayValidationOutcome.Fail(
                StatusCodes.Status401Unauthorized,
                "SESSION_RELAY_INVALID_SIGNATURE",
                "Session relay signature verification failed."
            );
        }

        var nonceOutcome = await TryConsumeNonceAsync(context, nonceValue, ct);
        if (nonceOutcome is not null)
            return nonceOutcome;

        context.Features.Set(new Identity.Application.Abstractions.SessionRelayDelivery());
        context.Items[AuthenticatedContextKey] = true;
        return SessionRelayValidationOutcome.Authenticated();
    }
}
