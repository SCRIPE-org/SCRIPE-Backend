using API.Security;
using Core.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace API.Middleware;

/// <summary>
/// Verifies that a request actually transited Cloudflare before any edge-supplied header
/// (CF-IPCountry, CF-Connecting-IP, X-Forwarded-For) is trusted.
///
/// Production architecture:  Client â†’ Cloudflare â†’ api.scripe.org â†’ Render.
/// Cloudflare adds a secret header (request-header Transform Rule). Direct hits to the
/// Render origin (or the onrender.com domain) lack it and are rejected with 403 — EXCEPT
/// the documented health probes, which Render calls directly.
///
/// On success the request is tagged via <see cref="CloudflareOriginContextExtensions"/>;
/// the geo/country resolver only trusts edge headers when that tag is present.
///
/// The secret is read from configuration (env: GeoIp__OriginVerificationSecret), compared
/// in fixed time, and NEVER logged.
/// </summary>
public sealed class CloudflareOriginVerificationMiddleware(
    RequestDelegate next,
    IOptions<GeoIpOptions> options,
    ILogger<CloudflareOriginVerificationMiddleware> logger
)
{
    private readonly GeoIpOptions _options = options.Value;

    public async Task InvokeAsync(HttpContext context)
    {
        var headerName = string.IsNullOrWhiteSpace(_options.OriginVerificationHeaderName)
            ? "X-Scripe-Origin-Verify"
            : _options.OriginVerificationHeaderName;

        var presented = context.Request.Headers[headerName].FirstOrDefault();

        var decision = CloudflareOriginVerifier.Decide(
            enforce: _options.RequireCloudflareOriginVerification,
            path: context.Request.Path,
            presentedSecret: presented,
            expectedSecret: _options.OriginVerificationSecret
        );

        switch (decision)
        {
            case OriginVerificationDecision.Rejected:
                // NEVER log the secret or the presented value — only the path + client IP.
                logger.LogWarning(
                    "Cloudflare origin verification FAILED for {Method} {Path} from {RemoteIp}. Rejected (403).",
                    context.Request.Method,
                    context.Request.Path,
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown"
                );

                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(
                    "{\"error\":\"forbidden\",\"message\":\"Origin verification required.\"}"
                );
                return;

            case OriginVerificationDecision.Allowed:
                // Request came through Cloudflare (or enforcement disabled in dev) — edge
                // headers may be trusted downstream (geo country resolution).
                context.SetCloudflareOriginVerified(true);
                break;

            case OriginVerificationDecision.Bypassed:
            default:
                // Health probe — allow through but DO NOT trust edge headers (no geo needed).
                break;
        }

        await next(context);
    }
}

/// <summary>Per-request marker that the Cloudflare origin secret was verified.</summary>
/// <summary>
/// Represents the CloudflareOriginContextExtensions type.
/// </summary>
public static class CloudflareOriginContextExtensions
{
    private const string VerifiedKey = "Scripe.CloudflareOriginVerified";

    public static void SetCloudflareOriginVerified(this HttpContext context, bool value) =>
        context.Items[VerifiedKey] = value;

    /// <summary>
    /// True only when the request passed Cloudflare origin verification (or in dev where
    /// enforcement is disabled). Geo/country trust of CF/proxy headers gates on this.
    /// </summary>
    public static bool IsCloudflareOriginVerified(this HttpContext context) =>
        context.Items.TryGetValue(VerifiedKey, out var v) && v is true;
}

/// <summary>Registration helper for <see cref="CloudflareOriginVerificationMiddleware"/>.</summary>
/// <summary>
/// Represents the CloudflareOriginVerificationExtensions type.
/// </summary>
public static class CloudflareOriginVerificationExtensions
{
    /// <summary>
    /// Adds the Cloudflare origin-verification middleware. Fails closed at startup if
    /// enforcement is enabled without a configured secret (mirrors the CORS fail-closed guard).
    /// Place AFTER CORS and BEFORE rate limiting / auth / controllers.
    /// </summary>
    public static IApplicationBuilder UseCloudflareOriginVerification(this IApplicationBuilder app)
    {
        var options = app.ApplicationServices.GetRequiredService<IOptions<GeoIpOptions>>().Value;

        if (
            options.RequireCloudflareOriginVerification
            && string.IsNullOrEmpty(options.OriginVerificationSecret)
        )
        {
            throw new InvalidOperationException(
                "GeoIp:RequireCloudflareOriginVerification is true but GeoIp:OriginVerificationSecret is not set. "
                    + "Provide it via the GeoIp__OriginVerificationSecret environment variable / secret store (fail-closed)."
            );
        }

        return app.UseMiddleware<CloudflareOriginVerificationMiddleware>();
    }
}
