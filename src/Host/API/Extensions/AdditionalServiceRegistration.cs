using System.IO.Compression;
using API.Middleware;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.ResponseCompression;

namespace API.Extensions;

/// <summary>
/// Registers additional platform services: Health Checks, Background Jobs,
/// SignalR, YARP Gateway, Response Caching/Compression, and configuration bindings.
/// </summary>
public static class AdditionalServiceRegistration
{
    /// <summary>
    /// Registers health checks, background jobs, SignalR, gateway, caching, and compression.
    /// </summary>
    [Obsolete]
    public static void RegisterAdditionalServices(this WebApplicationBuilder builder)
    {
        // Health Checks
        builder.Services.AddHealthCheckConfiguration();

        // Background Jobs (Hangfire-ready, see comments in BackgroundJobsConfiguration.cs)
        builder.Services.AddBackgroundJobsConfiguration(builder.Configuration);

        // SignalR for real-time audit event broadcasting
        builder.Services.AddSignalRConfiguration();

        // YARP Reverse Proxy Gateway (only active in Microservice mode)
        builder.Services.AddGatewayConfiguration(builder.Configuration);

        // Response caching (required by [ResponseCache(VaryByQueryKeys = ...)] on controllers)
        builder.Services.AddResponseCaching();

        // P5.2: CookieAuth options for httpOnly refresh token middleware
        builder.Services.Configure<CookieAuthOptions>(options =>
        {
            // Defaults are set in CookieAuthOptions class — override here if needed
        });

        // P0.1: Response Compression — Brotli (primary) + Gzip (fallback)
        builder.Services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
                new[]
                {
                    "application/json",
                    "text/plain",
                    "text/css",
                    "application/javascript",
                    "text/html",
                }
            );
        });
        builder.Services.Configure<BrotliCompressionProviderOptions>(o =>
            o.Level = CompressionLevel.Optimal
        );
        builder.Services.Configure<GzipCompressionProviderOptions>(o =>
            o.Level = CompressionLevel.SmallestSize
        );

        // Audit options (controls GET request logging per environment)
        builder.Services.Configure<Core.Application.Options.AuditOptions>(
            builder.Configuration.GetSection("AuditOptions")
        );
    }
}
