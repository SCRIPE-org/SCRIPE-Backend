using System.Threading.RateLimiting;
using API.Middleware;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Extensions;

/// <summary>
/// Rate limiting configuration extension methods registering the global DDoS ceiling,
/// tiered endpoint policies, and HMAC-authenticated session-relay client IP partitioning.
/// </summary>
public static partial class RateLimitingConfiguration
{
    /// <summary>
    /// Adds rate limiting services and named endpoint policies to the DI container.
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
            var globalPermitLimit = Math.Max(1, settings.GlobalLimit);
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                RateLimitPartition.GetFixedWindowLimiter(
                    "global",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = globalPermitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }
                )
            );

            options.AddFixedWindowLimiter(
                "Global",
                opt =>
                {
                    opt.PermitLimit = globalPermitLimit;
                    opt.Window = TimeSpan.FromMinutes(1);
                    opt.QueueLimit = 0;
                }
            );

            options.AddPolicy(
                "PerIp",
                context =>
                {
                    var clientIp = ResolveClientIp(context);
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

            options.AddPolicy(
                "Login",
                context =>
                {
                    var clientIp = ResolveClientIp(context);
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
                            SegmentsPerWindow = 6,
                            QueueLimit = 0,
                        }
                    );
                }
            );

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
                            SegmentsPerWindow = 6,
                            QueueLimit = 0,
                        }
                    );
                }
            );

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
                            SegmentsPerWindow = 6,
                            QueueLimit = 0,
                        }
                    );
                }
            );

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

            options.AddPolicy(
                "webhook",
                context =>
                {
                    var clientIp = ResolveClientIp(context);
                    return RateLimitPartition.GetSlidingWindowLimiter(
                        $"webhook:{clientIp}",
                        _ => new SlidingWindowRateLimiterOptions
                        {
                            PermitLimit = settings.WebhookLimit,
                            Window = TimeSpan.FromMinutes(1),
                            SegmentsPerWindow = 6,
                            QueueLimit = 0,
                        }
                    );
                }
            );

            RegisterAuthRateLimitPolicies(options, settings);

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/json";

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = (
                        (int)retryAfter.TotalSeconds
                    ).ToString();
                }

                var localizer =
                    context.HttpContext.RequestServices.GetService<Core.Application.Localization.ILocalizer>();
                var errorMessage =
                    localizer?["system.rateLimitExceeded"]
                    ?? "Too many requests. Please try again later.";

                await context.HttpContext.Response.WriteAsync(
                    $$"""{"error": "{{errorMessage}}"}""",
                    cancellationToken
                );
            };
        });

        return services;
    }

    /// <summary>
    /// Enables rate limiting middleware in the application pipeline when <see cref="RateLimitingSettings.Enabled"/> is true.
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
    /// Resolves the rate-limit client IP partition key, honoring <c>X-Scripe-Session-Relay-Client-Ip</c>
    /// strictly when <see cref="SessionRelayAuthenticator"/> has HMAC-authenticated the request.
    /// </summary>
    public static string ResolveClientIp(HttpContext context)
    {
        if (
            context.Items.TryGetValue(
                SessionRelayAuthenticator.AuthenticatedContextKey,
                out var authFlag
            )
            && authFlag is true
            && context.Request.Headers.TryGetValue(
                SessionRelayAuthenticator.ClientIpHeader,
                out var relayClientIp
            )
        )
        {
            var trimmed = relayClientIp.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(trimmed))
            {
                return trimmed;
            }
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static string GetPartitionKey(HttpContext context) =>
        context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? context.User?.FindFirst("sub")?.Value
        ?? ResolveClientIp(context);
}
