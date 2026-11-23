using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Extensions;

/// <summary>
/// Rate limiting settings from appsettings.json
///
/// Tiered rate limiting strategy:
///   • Login       – Strictest: brute-force protection on auth endpoints
///   • Mutation    – Moderate: prevents automated create/update/delete abuse
///   • ReadApi     – Lenient: normal page loads, but catches infinite loops
///   • ExportHeavy – Strict: expensive report/export operations
///   • Global      – DDoS ceiling for the whole server
///   • PerIp       – General per-IP ceiling
///   • PerUser     – General per-user ceiling
/// </summary>
public class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    /// <summary>
    /// Master switch to disable all rate limiting.
    /// </summary>
    public bool Enabled { get; set; } = true;

    // ─── Global ceiling ───────────────────────────────────────────────
    /// <summary>Global limit: max requests per minute for entire application (DDoS ceiling).</summary>
    public int GlobalLimit { get; set; } = 1000;

    // ─── Per-IP ceiling ───────────────────────────────────────────────
    /// <summary>Per-IP limit: max requests per minute per IP address.</summary>
    public int PerIpLimit { get; set; } = 200;

    // ─── Login / brute-force ──────────────────────────────────────────
    /// <summary>Login limit: max login + 2FA-verify attempts per 5 minutes per IP.</summary>
    public int LoginLimit { get; set; } = 10;

    // ─── Read (GET) ───────────────────────────────────────────────────
    /// <summary>Read limit: max GET requests per minute per user. Catches infinite loops.</summary>
    public int ReadLimit { get; set; } = 200;

    // ─── Mutation (POST/PUT/DELETE non-auth) ──────────────────────────
    /// <summary>Mutation limit: max create/update/delete requests per minute per user.</summary>
    public int MutationLimit { get; set; } = 30;

    // ─── Per-user ceiling ─────────────────────────────────────────────
    /// <summary>Per-user sliding-window limit: max total requests per minute per authenticated user.</summary>
    public int PerUserLimit { get; set; } = 100;

    // ─── Export / heavy ───────────────────────────────────────────────
    /// <summary>Export limit: max export/download/report requests per minute per user.</summary>
    public int ExportHeavyLimit { get; set; } = 5;

    // ─── Webhook / unauthenticated ────────────────────────────────────
    /// <summary>Webhook limit: max webhook POSTs per minute per IP. Protects HMAC-verified endpoints from DDoS.</summary>
    public int WebhookLimit { get; set; } = 500;

    // ─── Auth-specific policies ───────────────────────────────────────
    /// <summary>Signup limit: max signup attempts per hour per IP (prevents tenant spam).</summary>
    public int SignupLimit { get; set; } = 3;

    /// <summary>Phone OTP send limit: max SMS OTP sends per 15 min per IP (prevents SMS bombing).</summary>
    public int PhoneOtpSendLimit { get; set; } = 3;

    /// <summary>Passkey auth limit: max WebAuthn auth attempts per 15 min per IP.</summary>
    public int PasskeyAuthLimit { get; set; } = 12;

    /// <summary>QR poll limit: max QR session status checks per minute per session (generous for polling).</summary>
    public int QrPollLimit { get; set; } = 60;

    /// <summary>Password reset / recovery limit: max attempts per window per IP.</summary>
    public int PasswordResetLimit { get; set; } = 5;

    /// <summary>Password reset limiter window duration in minutes.</summary>
    public int PasswordResetWindowMinutes { get; set; } = 15;

    /// <summary>Token refresh / logout limit: max requests per minute per IP.</summary>
    public int TokenRefreshLimit { get; set; } = 20;
}

/// <summary>
/// Rate limiting configuration extension methods.
/// Uses built-in .NET rate limiting (no external packages needed).
///
/// Policy names (use these in [EnableRateLimiting("...")] attributes):
///   "Global"       – fixed window, per server
///   "PerIp"        – fixed window, partitioned by IP
///   "Login"        – fixed window, partitioned by IP (strict for auth)
///   "read-api"     – sliding window, partitioned by user or IP
///   "mutation-api" – sliding window, partitioned by user or IP
///   "per-user"     – sliding window, partitioned by user or IP
///   "export-heavy" – fixed window, partitioned by user or IP
/// </summary>
public static class RateLimitingConfiguration
{
    /// <summary>
    /// Add rate limiting services to the DI container.
    /// </summary>
    public static IServiceCollection AddRateLimitingConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var settings =
            configuration.GetSection(RateLimitingSettings.SectionName).Get<RateLimitingSettings>()
            ?? new RateLimitingSettings();

        if (!settings.Enabled)
        {
            return services;
        }

        services.AddRateLimiter(options =>
        {
            // ─── Global policy: DDoS ceiling ────────────────────────────────
            options.AddFixedWindowLimiter(
                "Global",
                opt =>
                {
                    opt.PermitLimit = settings.GlobalLimit;
                    opt.Window = TimeSpan.FromMinutes(1);
                    opt.QueueLimit = 0;
                }
            );

            // ─── Per-IP policy: general abuse protection ────────────────────
            options.AddPolicy(
                "PerIp",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(
                        clientIp,
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.PerIpLimit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Login policy: strict brute-force protection ────────────────
            // Applied ONLY to /login and /2fa/verify endpoints (not /principal, /refresh)
            options.AddPolicy(
                "Login",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(
                        $"login:{clientIp}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.LoginLimit,
                            Window = TimeSpan.FromMinutes(5),
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Read API policy: catches infinite loops / rapid polling ────
            // GET requests for page data. Generous limit but catches 100+ req/s bugs.
            options.AddPolicy(
                "read-api",
                context =>
                {
                    var userId = GetPartitionKey(context);

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"read:{userId}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = settings.ReadLimit,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6, // 10-second segments
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Mutation API policy: prevents automated CUD abuse ──────────
            // POST/PUT/DELETE for create/update/delete. No human does 30 deletes/min.
            options.AddPolicy(
                "mutation-api",
                context =>
                {
                    var userId = GetPartitionKey(context);

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"mutation:{userId}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = settings.MutationLimit,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6, // 10-second segments
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Per-user policy: total ceiling per authenticated user ──────
            options.AddPolicy(
                "per-user",
                context =>
                {
                    var userId = GetPartitionKey(context);

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"user:{userId}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = settings.PerUserLimit,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6, // 10-second segments
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Export-heavy policy: expensive operations ──────────────────
            options.AddPolicy(
                "export-heavy",
                context =>
                {
                    var userId = GetPartitionKey(context);

                    return RateLimitPartition.GetFixedWindowLimiter(
                        $"export:{userId}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.ExportHeavyLimit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Webhook policy: protects unauthenticated webhook endpoints ─
            // Generous limit (Stripe can burst ~50 events/second during
            // subscription lifecycle events). Protects against external DDoS
            // on HMAC verification which is CPU-intensive.
            options.AddPolicy(
                "webhook",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"webhook:{clientIp}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = settings.WebhookLimit,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6, // 10-second segments
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Signup policy: prevents tenant spam ────────────────────────
            // 3 registration attempts per hour per IP — legitimate users rarely
            // need more, but bots will hammer this endpoint.
            options.AddPolicy(
                "signup",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(
                        $"signup:{clientIp}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.SignupLimit,
                            Window = TimeSpan.FromHours(1),
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Signup status poll policy: bounded finalize-page polling ───
            // 60 checks per minute per IP — generous for the 3s→10s polling
            // cadence of /signup/finalize but prevents ref enumeration abuse.
            options.AddPolicy(
                "signup-status",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"signup-status:{clientIp}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = 60,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6,
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Phone OTP send policy: prevents SMS bombing ────────────────
            // 3 SMS sends per 15 min per IP — stops attackers from running up
            // SMS provider bills.
            options.AddPolicy(
                "phone-otp-send",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(
                        $"phone-otp:{clientIp}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.PhoneOtpSendLimit,
                            Window = TimeSpan.FromMinutes(15),
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Passkey auth policy: brute-force protection ────────────────
            // 12 WebAuthn authentication attempts per 15 min per IP — supports
            // multi-step assertion ceremonies and retries while curbing abuse.
            options.AddPolicy(
                "passkey-auth",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetFixedWindowLimiter(
                        $"passkey:{clientIp}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.PasskeyAuthLimit,
                            Window = TimeSpan.FromMinutes(15),
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── QR poll policy: bounded polling ────────────────────────────
            // 60 status checks per minute per IP — generous for 3s polling
            // intervals but prevents abuse.
            options.AddPolicy(
                "qr-poll",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"qr-poll:{clientIp}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = settings.QrPollLimit,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6,
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Password reset policy: brute-force protection ──────────────
            // 5 attempts per 15 min per IP — stops enumeration and OTP brute-force
            // on the request-password-reset endpoints for both users and admins.
            options.AddPolicy(
                "password-reset",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    var endpointKey = (context.Request.Path.Value ?? "unknown").TrimEnd('/').ToLowerInvariant();
                    var permitLimit = settings.PasswordResetLimit > 0 ? settings.PasswordResetLimit : 5;
                    var windowMinutes =
                        settings.PasswordResetWindowMinutes > 0
                            ? settings.PasswordResetWindowMinutes
                            : 15;

                    return RateLimitPartition.GetFixedWindowLimiter(
                        $"password-reset:{endpointKey}:{clientIp}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = permitLimit,
                            Window = TimeSpan.FromMinutes(windowMinutes),
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── Token refresh policy: prevents refresh farming ──────────────
            // 20 refreshes per minute per IP (sliding, 4 segments = 15s buckets).
            // Allows normal token rotation but blocks automated refresh farming.
            options.AddPolicy(
                "token-refresh",
                context =>
                {
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    var permitLimit = settings.TokenRefreshLimit > 0 ? settings.TokenRefreshLimit : 20;

                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"token-refresh:{clientIp}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = permitLimit,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 4,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = 0,
                        }
                    );
                }
            );

            // ─── 429 response body ─────────────────────────────────────────
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/json";

                // Include Retry-After header when available
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = (
                        (int)retryAfter.TotalSeconds
                    ).ToString();
                }

                // Resolve ILocalizer to get localized error message
                var localizer =
                    context.HttpContext.RequestServices.GetService<Core.Application.Localization.ILocalizer>();
                var errorMessage =
                    localizer?["system.rateLimitExceeded"]
                    ?? "Too many requests. Please try again later.";

                // Use simple string interpolation for JSON to avoid overhead,
                // assuming the localized string doesn't contain unescaped quotes (it shouldn't).
                // For strict safety we could use JsonSerializer, but this is a low-level middleware.
                await context.HttpContext.Response.WriteAsync(
                    $$"""{"error": "{{errorMessage}}"}""",
                    cancellationToken
                );
            };
        });

        return services;
    }

    /// <summary>
    /// Use rate limiting middleware in the application pipeline.
    /// </summary>
    public static IApplicationBuilder UseRateLimitingConfiguration(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings =
            configuration.GetSection(RateLimitingSettings.SectionName).Get<RateLimitingSettings>()
            ?? new RateLimitingSettings();

        if (settings.Enabled)
        {
            app.UseRateLimiter();
        }

        return app;
    }

    /// <summary>
    /// Extract partition key: prefer authenticated user ID, fall back to IP.
    /// </summary>
    private static string GetPartitionKey(HttpContext context)
    {
        return context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? context.User?.FindFirst("sub")?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";
    }
}
