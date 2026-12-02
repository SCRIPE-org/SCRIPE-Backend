using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace API.Extensions;

/// <summary>
/// Settings for configuring ForwardedHeadersOptions from configuration.
/// Section name: "ForwardedHeaders"
/// </summary>
public sealed class ForwardedHeadersSettings
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>
    /// Master switch for forwarded headers processing. Defaults to true.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Explicit list of trusted proxy IP addresses (e.g., "10.0.0.1", "192.168.1.50").
    /// </summary>
    public List<string> KnownProxies { get; set; } = new();

    /// <summary>
    /// Explicit list of trusted proxy CIDR networks (e.g., "10.0.0.0/8", "172.16.0.0/12").
    /// Bound to options.KnownIPNetworks using .NET 10 System.Net.IPNetwork.
    /// </summary>
    public List<string> KnownNetworks { get; set; } = new();

    /// <summary>
    /// Maximum number of proxy entries processed from X-Forwarded-For. Defaults to 1.
    /// </summary>
    public int ForwardLimit { get; set; } = 1;

    /// <summary>
    /// Explicitly trust loopback proxies (127.0.0.1 and ::1).
    /// Defaults to false so native local development without a reverse proxy
    /// does NOT allow untrusted X-Forwarded-For headers from localhost clients to spoof RemoteIpAddress.
    /// </summary>
    public bool TrustLoopback { get; set; } = false;

    /// <summary>
    /// Explicitly trust RFC1918 and CGNAT private proxy networks (<c>10.0.0.0/8</c>,
    /// <c>172.16.0.0/12</c>, <c>192.168.0.0/16</c>, <c>100.64.0.0/10</c> — e.g. Railway/cloud
    /// internal edge proxies). Defaults to <see langword="false"/> (fail-closed) unless opted in.
    /// </summary>
    public bool TrustPrivateProxyNetworks { get; set; } = false;
}

/// <summary>
/// S0.17: Forwarded Headers configuration.
///
/// When running behind a reverse proxy (Render, nginx, AWS ALB, Cloudflare, IIS),
/// the application sees the PROXY's IP instead of the real client IP.
/// This middleware reads X-Forwarded-For and X-Forwarded-Proto headers
/// and populates HttpContext.Connection.RemoteIpAddress with the real client IP.
///
/// 🔒 TRUST BOUNDARY SECURITY:
/// Arbitrary forwarded headers MUST NEVER be trusted blindly. Untrusted clients
/// can inject spoofed X-Forwarded-For headers to bypass rate limiting or falsify audit trails.
/// Proxies or proxy networks must be configured explicitly. In unconfigured or native
/// development environments without a reverse proxy, untrusted forwarded headers are ignored.
///
/// MUST be the FIRST middleware in the pipeline — before any middleware
/// that reads RemoteIpAddress (rate limiting, request logging, audit, etc.).
/// </summary>
public static class ForwardedHeadersConfiguration
{
    private static readonly string[] PrivateProxyCidrs =
    [
        "10.0.0.0/8",
        "172.16.0.0/12",
        "192.168.0.0/16",
        "100.64.0.0/10",
    ];

    /// <summary>
    /// Add forwarded headers services to DI with explicit, secure trust boundary.
    /// </summary>
    public static IServiceCollection AddForwardedHeadersConfiguration(
        this IServiceCollection services,
        IConfiguration? configuration = null
    )
    {
        if (configuration != null)
        {
            var settings =
                configuration
                    .GetSection(ForwardedHeadersSettings.SectionName)
                    .Get<ForwardedHeadersSettings>()
                ?? new ForwardedHeadersSettings();

            services.Configure<ForwardedHeadersOptions>(options =>
            {
                ConfigureForwardedHeadersOptions(options, settings);
            });
        }
        else
        {
            services
                .AddOptions<ForwardedHeadersOptions>()
                .Configure<IServiceProvider>(
                    (options, sp) =>
                    {
                        var config = sp.GetService<IConfiguration>();
                        var settings =
                            config
                                ?.GetSection(ForwardedHeadersSettings.SectionName)
                                .Get<ForwardedHeadersSettings>()
                            ?? new ForwardedHeadersSettings();

                        ConfigureForwardedHeadersOptions(options, settings);
                    }
                );
        }

        return services;
    }

    /// <summary>
    /// Configures ForwardedHeadersOptions based on ForwardedHeadersSettings.
    /// Exposed for isolated unit and regression testing.
    /// </summary>
    public static void ConfigureForwardedHeadersOptions(
        ForwardedHeadersOptions options,
        ForwardedHeadersSettings settings
    )
    {
        if (!settings.Enabled)
        {
            options.ForwardedHeaders = ForwardedHeaders.None;
            return;
        }

        options.ForwardedHeaders =
            ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        // Clear default loopback assumptions
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();

        bool hasConfiguredTrust = false;

        // 1. Explicitly trusted proxy IPs
        if (settings.KnownProxies != null)
        {
            foreach (var proxy in settings.KnownProxies)
            {
                if (
                    !string.IsNullOrWhiteSpace(proxy)
                    && IPAddress.TryParse(proxy.Trim(), out var ip)
                )
                {
                    options.KnownProxies.Add(ip);
                    hasConfiguredTrust = true;
                }
            }
        }

        // 2. Explicitly trusted proxy CIDR networks using .NET 10 System.Net.IPNetwork
        if (settings.KnownNetworks != null)
        {
            foreach (var network in settings.KnownNetworks)
            {
                if (
                    !string.IsNullOrWhiteSpace(network)
                    && System.Net.IPNetwork.TryParse(network.Trim(), out var ipNetwork)
                )
                {
                    options.KnownIPNetworks.Add(ipNetwork);
                    hasConfiguredTrust = true;
                }
            }
        }

        // 3. Optional explicit RFC1918 + CGNAT private proxy network trust (e.g. Railway internal edge proxies)
        if (settings.TrustPrivateProxyNetworks)
        {
            foreach (var cidr in PrivateProxyCidrs)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
            }

            hasConfiguredTrust = true;
        }

        // 4. Optional explicit loopback trust (only when explicitly enabled)
        if (settings.TrustLoopback)
        {
            options.KnownProxies.Add(IPAddress.Loopback);
            options.KnownProxies.Add(IPAddress.IPv6Loopback);
            hasConfiguredTrust = true;
        }

        // 5. Critical security guard:
        // In ASP.NET Core ForwardedHeadersMiddleware, if BOTH KnownProxies and KnownIPNetworks are empty,
        // CheckKnownAddress(address) returns true, disabling proxy validation and trusting ALL callers!
        // To fail closed when no proxies are configured:
        // We add an unroutable sentinel address (IPAddress.None = 255.255.255.255) to ensure
        // KnownProxies is not empty, causing CheckKnownAddress to return false for all normal incoming connections.
        if (!hasConfiguredTrust)
        {
            options.KnownProxies.Add(IPAddress.None);
        }

        options.ForwardLimit = Math.Max(1, settings.ForwardLimit);
    }

    /// <summary>
    /// Use forwarded headers middleware.
    /// MUST be called as the VERY FIRST middleware before anything else.
    /// </summary>
    public static IApplicationBuilder UseForwardedHeadersConfiguration(this IApplicationBuilder app)
    {
        return app.UseForwardedHeaders();
    }
}
