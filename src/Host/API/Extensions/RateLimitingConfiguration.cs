using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Extensions;

/// <summary>
/// Rate limiting settings from appsettings.json
/// </summary>
public class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    /// <summary>
    /// Enable rate limiting. Set to false to disable all rate limiting.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Global rate limit: Maximum requests per minute for the entire application.
    /// Protects against DDoS attacks.
    /// </summary>
    public int GlobalLimit { get; set; } = 1000;

    /// <summary>
    /// Per-IP rate limit: Maximum requests per minute per IP address.
    /// Protects against abuse from a single source.
    /// </summary>
    public int PerIpLimit { get; set; } = 60;

    /// <summary>
    /// Login endpoint rate limit: Maximum login attempts per 5 minutes.
    /// Protects against brute force attacks.
    /// </summary>
    public int LoginLimit { get; set; } = 10;
}

/// <summary>
/// Rate limiting configuration extension methods.
/// Uses built-in .NET rate limiting (no external packages needed).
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
            // Global policy: Protects entire application
            options.AddFixedWindowLimiter(
                "Global",
                opt =>
                {
                    opt.PermitLimit = settings.GlobalLimit;
                    opt.Window = TimeSpan.FromMinutes(1);
                    opt.QueueLimit = 0;
                }
            );

            // Per-IP policy: Partition by client IP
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

            // Login policy: Strict limit for authentication endpoints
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

            // Configure rejection response
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsync(
                    """{"error":"Too many requests. Please try again later."}""",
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
}
