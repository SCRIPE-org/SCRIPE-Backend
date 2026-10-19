
using Core.Application.Abstractions;

namespace API.Middleware;

/// <summary>
/// P6.3: Request Replay Protection middleware.
///
/// Strategy:
/// - Frontend sends X-Request-Timestamp (epoch ms) and X-Request-Nonce (UUID) on mutating requests
/// - This middleware validates:
///   1. |server_time - timestamp| &lt; 5 minutes → reject stale requests
///   2. Nonce format is a valid UUID/Guid (length &lt;= 36) → prevent cache resource/memory exhaustion
///   3. Nonce not in cache → reject replayed requests (cache TTL = 10 min)
/// - Skips GET, HEAD, OPTIONS (safe methods) and unauthenticated requests
/// </summary>
public sealed class ReplayProtectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ReplayProtectionMiddleware> _logger;
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan NonceCacheTtl = TimeSpan.FromMinutes(10);

    public ReplayProtectionMiddleware(
        RequestDelegate next,
        ILogger<ReplayProtectionMiddleware> logger
    )
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ICacheService cache)
    {
        // Skip safe methods
        var method = context.Request.Method;
        if (
            HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
        )
        {
            await _next(context);
            return;
        }

        // Skip SignalR hub paths — the SignalR client library sends POST requests
        // to /hubs/*/negotiate internally and cannot inject custom headers.
        if (context.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Skip OpenIddict endpoints — client apps and consent forms use standard OIDC
        // CSRF mechanisms (state param, consent_ticket) and cannot inject custom replay headers
        if (context.Request.Path.StartsWithSegments("/connect", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Skip unauthenticated requests
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        var timestampHeader = context.Request.Headers["X-Request-Timestamp"].FirstOrDefault();
        var nonceHeader = context.Request.Headers["X-Request-Nonce"].FirstOrDefault();

        // S0.19: Replay headers are MANDATORY on all authenticated mutations.
        // Reject requests with missing headers — no gradual rollout bypass.
        if (string.IsNullOrEmpty(timestampHeader) || string.IsNullOrEmpty(nonceHeader))
        {
            _logger.LogWarning(
                "Replay protection: missing {Missing} header for {Method} {Path}",
                string.IsNullOrEmpty(timestampHeader) ? "X-Request-Timestamp" : "X-Request-Nonce",
                method,
                context.Request.Path
            );

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":400,"errorCode":"MISSING_REPLAY_HEADERS","message":"X-Request-Timestamp and X-Request-Nonce headers are required for mutating requests"}"""
            );
            return;
        }

        // Validate nonce format to prevent cache resource exhaustion (max 36 chars, UUID/Guid format)
        if (nonceHeader.Length > 36 || !Guid.TryParse(nonceHeader, out _))
        {
            _logger.LogWarning(
                "Replay protection: invalid nonce format ({NonceLength} chars) for {Method} {Path}",
                nonceHeader.Length,
                method,
                context.Request.Path
            );

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":400,"errorCode":"INVALID_NONCE","message":"Invalid request nonce format. Nonce must be a valid UUID."}"""
            );
            return;
        }

        // Validate timestamp freshness
        if (!long.TryParse(timestampHeader, out var timestampMs))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":400,"errorCode":"INVALID_TIMESTAMP","message":"Invalid request timestamp"}"""
            );
            return;
        }

        DateTimeOffset requestTime;
        try
        {
            requestTime = DateTimeOffset.FromUnixTimeMilliseconds(timestampMs);
        }
        catch (ArgumentOutOfRangeException)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":400,"errorCode":"INVALID_TIMESTAMP","message":"Request timestamp is outside the supported range"}"""
            );
            return;
        }

        var serverTime = DateTimeOffset.UtcNow;
        var drift = (serverTime - requestTime).Duration();

        if (drift > MaxClockSkew)
        {
            _logger.LogWarning(
                "Replay protection: stale request ({DriftSeconds}s drift) for {Method} {Path}",
                drift.TotalSeconds,
                method,
                context.Request.Path
            );

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":400,"errorCode":"STALE_REQUEST","message":"Request timestamp is too old"}"""
            );
            return;
        }

        // Atomically claim the nonce before invoking the endpoint. A read-then-write sequence
        // admits concurrent requests carrying the same nonce on both single- and multi-host paths.
        var cacheKey = $"replay-nonce:{nonceHeader}";
        bool claimed;
        try
        {
            claimed = await cache.TryAddAsync(cacheKey, "1", NonceCacheTtl, context.RequestAborted);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Replay protection nonce claim failed for {Method}; rejecting the mutation.",
                method);

            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":503,"errorCode":"REPLAY_PROTECTION_UNAVAILABLE","message":"Request replay protection is temporarily unavailable"}""",
                context.RequestAborted);
            return;
        }

        if (!claimed)
        {
            _logger.LogWarning(
                "Replay protection: duplicate nonce {Nonce} for {Method} {Path}",
                nonceHeader,
                method,
                context.Request.Path
            );

            context.Response.StatusCode = StatusCodes.Status409Conflict;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                """{"statusCode":409,"errorCode":"REQUEST_REPLAY_DETECTED","message":"Duplicate request detected"}"""
            );
            return;
        }

        await _next(context);
    }
}

/// <summary>
/// Extension methods for Replay Protection middleware registration
/// </summary>
public static class ReplayProtectionMiddlewareExtensions
{
    /// <summary>
    /// P6.3: Register request replay protection middleware.
    /// Must be placed AFTER UseAuthentication/UseAuthorization.
    /// </summary>
    public static IApplicationBuilder UseReplayProtection(this IApplicationBuilder app)
    {
        return app.UseMiddleware<ReplayProtectionMiddleware>();
    }
}
