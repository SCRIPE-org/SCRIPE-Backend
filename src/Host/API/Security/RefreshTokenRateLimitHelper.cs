using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using API.Extensions;
using API.Middleware;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace API.Security;

/// <summary>
/// Transport-aware token-refresh rate-limiting helpers (<c>F-BE-ARCH-04</c>).
/// Cookie-authenticated web requests partition synchronously by NAT ceiling + cookie hash prefix;
/// JSON-body mobile and relay requests use a NAT-safe IP ceiling in middleware and enforce per-token
/// burst caps asynchronously after model binding without blocking on sync request-body IO.
/// </summary>
internal static class RefreshTokenRateLimitHelper
{
    internal static int ResolveNatIpLimit(RateLimitingSettings settings) =>
        settings.TokenRefreshNatLimit > 0 && settings.TokenRefreshNatLimit != 120
            ? settings.TokenRefreshNatLimit
            : Math.Max(
                settings.TokenRefreshNatLimit > 0 ? settings.TokenRefreshNatLimit : 120,
                settings.TokenRefreshLimit
            );

    internal static int ResolvePerTokenLimit(RateLimitingSettings settings)
    {
        if (settings.TokenRefreshPerTokenLimit > 0)
        {
            return settings.TokenRefreshPerTokenLimit;
        }

        return settings.TokenRefreshLimit > 0 ? Math.Min(settings.TokenRefreshLimit, 20) : 10;
    }

    internal static string? ResolveIncomingRefreshCookie(HttpContext? context)
    {
        if (context is null)
        {
            return null;
        }

        var configuredCookieName = context
            .RequestServices?.GetService<IOptions<BrandingSettings>>()
            ?.Value?.RefreshTokenCookie;

        if (
            !string.IsNullOrWhiteSpace(configuredCookieName)
            && context.Request.Cookies.TryGetValue(configuredCookieName, out var configuredToken)
            && !string.IsNullOrWhiteSpace(configuredToken)
        )
        {
            return configuredToken;
        }

        var optionCookieName = context
            .RequestServices?.GetService<IOptions<CookieAuthOptions>>()
            ?.Value?.CookieName;

        if (
            !string.IsNullOrWhiteSpace(optionCookieName)
            && context.Request.Cookies.TryGetValue(optionCookieName, out var optionToken)
            && !string.IsNullOrWhiteSpace(optionToken)
        )
        {
            return optionToken;
        }

        if (
            context.Request.Cookies.TryGetValue("scr_refresh_token", out var defaultToken)
            && !string.IsNullOrWhiteSpace(defaultToken)
        )
        {
            return defaultToken;
        }

        return null;
    }

    internal static bool IsRelayAuthenticated(HttpContext? context) =>
        context is not null
        && context.Items.TryGetValue(
            CookieAuthMiddleware.RelayAuthenticatedContextKey,
            out var relayAuth
        )
        && relayAuth is true;

    internal static string ComputeTokenHashPrefix(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    internal static RateLimitPartition<string> BuildMiddlewarePartition(
        HttpContext context,
        RateLimitingSettings settings,
        IRateLimitCounterStore store,
        string clientIp,
        TimeProvider? timeProvider = null
    )
    {
        var natLimit = ResolveNatIpLimit(settings);
        var cookieToken = IsRelayAuthenticated(context)
            ? null
            : ResolveIncomingRefreshCookie(context);
        var window = TimeSpan.FromMinutes(1);
        var effectiveTimeProvider = timeProvider
            ?? context.RequestServices?.GetService<TimeProvider>()
            ?? TimeProvider.System;

        if (!string.IsNullOrEmpty(cookieToken))
        {
            var tokenHash = ComputeTokenHashPrefix(cookieToken);
            var perTokenLimit = ResolvePerTokenLimit(settings);
            var partitionKey = $"token-refresh:cookie:{clientIp}:{tokenHash}";

            return RateLimitPartition.Get(partitionKey, _ => new CookieRefreshRateLimiter(
                store,
                clientIp,
                tokenHash,
                perTokenLimit,
                natLimit,
                effectiveTimeProvider
            ));
        }

        return RateLimitPartition.Get(
            $"token-refresh:nat:{clientIp}",
            key => new DistributedStoreRateLimiter(
                store,
                key,
                natLimit,
                window,
                slidingWindow: true,
                effectiveTimeProvider
            )
        );
    }

    internal static async Task<IActionResult?> TryEnforceBodyRefreshBurstLimitAsync(
        HttpContext? context,
        string? rawRefreshToken
    )
    {
        if (context is null || string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return null;
        }

        if (!IsRelayAuthenticated(context))
        {
            var cookieToken = ResolveIncomingRefreshCookie(context);
            if (!string.IsNullOrEmpty(cookieToken))
            {
                if (
                    !string.Equals(
                        cookieToken.Trim(),
                        rawRefreshToken.Trim(),
                        StringComparison.Ordinal
                    )
                )
                {
                    const string conflictMessage =
                        "Conflicting refresh tokens supplied in cookie and request body.";
                    return new BadRequestObjectResult(
                        new
                        {
                            statusCode = StatusCodes.Status400BadRequest,
                            errorCode = ErrorCodes.ValidationFailed,
                            message = conflictMessage,
                            error = conflictMessage,
                        }
                    );
                }

                // Exact-match cookie refresh was already per-token throttled in middleware.
                return null;
            }
        }

        var store = context.RequestServices?.GetService<IRateLimitCounterStore>();
        if (store is null)
        {
            return null;
        }

        var settings = context.RequestServices?.GetService<IOptions<RateLimitingSettings>>()?.Value
            ?? new RateLimitingSettings();
        if (!settings.Enabled)
        {
            return null;
        }

        var clientIp = RateLimitingConfiguration.ResolveClientIp(context);
        var tokenHash = ComputeTokenHashPrefix(rawRefreshToken);
        var perTokenLimit = ResolvePerTokenLimit(settings);

        var lease = await store.TryAcquireAsync(
            $"token-refresh:tok:{clientIp}:{tokenHash}",
            TimeSpan.FromMinutes(1),
            perTokenLimit,
            slidingWindow: true,
            context.RequestAborted
        );

        if (lease.IsAcquired)
        {
            return null;
        }

        var retrySeconds = lease.RetryAfter.HasValue
            ? Math.Max(1, (int)Math.Ceiling(lease.RetryAfter.Value.TotalSeconds))
            : 60;
        context.Response.Headers.RetryAfter = retrySeconds.ToString(CultureInfo.InvariantCulture);

        var localizer = context.RequestServices?.GetService<ILocalizer>();
        var message = ResolveRateLimitMessage(localizer);

        return new ObjectResult(
            new
            {
                statusCode = StatusCodes.Status429TooManyRequests,
                errorCode = ErrorCodes.RateLimitExceeded,
                message,
                error = message,
            }
        )
        {
            StatusCode = StatusCodes.Status429TooManyRequests,
        };
    }

    internal static string ResolveRateLimitMessage(ILocalizer? localizer)
    {
        var localized = localizer?["system.rateLimitExceeded"];
        return string.IsNullOrWhiteSpace(localized) || localized == "system.rateLimitExceeded"
            ? "Too many requests. Please try again later."
            : localized;
    }

    internal static async ValueTask HandleRejectedAsync(
        Microsoft.AspNetCore.RateLimiting.OnRejectedContext context,
        CancellationToken cancellationToken
    )
    {
        context.HttpContext.Response.ContentType = "application/json";

        var retrySeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
            : 60;
        context.HttpContext.Response.Headers.RetryAfter = retrySeconds.ToString(
            CultureInfo.InvariantCulture
        );

        var localizer = context.HttpContext.RequestServices.GetService<ILocalizer>();
        var errorMessage = ResolveRateLimitMessage(localizer);
        var payload = System.Text.Json.JsonSerializer.Serialize(
            new
            {
                statusCode = StatusCodes.Status429TooManyRequests,
                errorCode = ErrorCodes.RateLimitExceeded,
                message = errorMessage,
                error = errorMessage,
            }
        );

        await context.HttpContext.Response.WriteAsync(payload, cancellationToken);
    }
}
