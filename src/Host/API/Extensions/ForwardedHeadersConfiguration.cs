
using Microsoft.AspNetCore.HttpOverrides;

namespace API.Extensions;

/// <summary>
/// S0.17: Forwarded Headers configuration.
///
/// Fixes the ::1 / 127.0.0.1 IP address issue.
///
/// When running behind a reverse proxy (Render, nginx, AWS ALB, IIS),
/// the application sees the PROXY's IP instead of the real client IP.
/// This middleware reads X-Forwarded-For and X-Forwarded-Proto headers
/// and populates HttpContext.Connection.RemoteIpAddress with the real client IP.
///
/// MUST be the FIRST middleware in the pipeline — before any middleware
/// that reads RemoteIpAddress (rate limiting, request logging, audit, etc.).
/// </summary>
public static class ForwardedHeadersConfiguration
{
    /// <summary>
    /// Add forwarded headers services to DI.
    /// </summary>
    public static IServiceCollection AddForwardedHeadersConfiguration(
        this IServiceCollection services
    )
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // Clear known networks/proxies to accept forwarding from ANY proxy.
            // Required for cloud platforms (Render, AWS, Azure, GCP) where
            // proxy IPs are dynamic and not known in advance.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();

            // Limit the number of proxy entries processed from X-Forwarded-For.
            // Set to 2 to handle typical cloud setups (CDN → Load Balancer → App).
            // The rightmost entry is the most trustworthy.
            options.ForwardLimit = 2;
        });

        return services;
    }

    /// <summary>
    /// Use forwarded headers middleware.
    /// MUST be called as the VERY FIRST middleware before anything else.
    /// </summary>
    public static IApplicationBuilder UseForwardedHeadersConfiguration(
        this IApplicationBuilder app
    )
    {
        return app.UseForwardedHeaders();
    }
}
