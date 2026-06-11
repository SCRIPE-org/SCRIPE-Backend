
using Core.Infrastructure.Architecture;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace API.Extensions;

/// <summary>
/// YARP reverse proxy gateway configuration for microservice mode.
/// In monolith mode, this is a no-op — all modules are in-process.
/// </summary>
public static class GatewayConfiguration
{
    /// <summary>
    /// Add YARP gateway services if running in Microservice mode.
    /// In Monolith mode, this is a no-op.
    /// </summary>
    public static IServiceCollection AddGatewayConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var archOptions = new ArchitectureOptions();
        configuration.GetSection(ArchitectureOptions.SectionName).Bind(archOptions);

        if (!archOptions.IsMicroservice)
        {
            // Monolith mode — no gateway needed, all modules are in-process
            return services;
        }

        // Microservice mode — configure YARP reverse proxy
        // Routes are built dynamically from ServiceDiscovery config
        var discoveryOptions = new ServiceDiscoveryOptions();
        configuration.GetSection(ServiceDiscoveryOptions.SectionName).Bind(discoveryOptions);

        if (discoveryOptions.Services.Count == 0)
        {
            // No services configured — nothing to proxy
            return services;
        }

        // Build YARP configuration from service discovery
        var routes = new List<Yarp.ReverseProxy.Configuration.RouteConfig>();
        var clusters = new List<Yarp.ReverseProxy.Configuration.ClusterConfig>();

        foreach (var (moduleName, baseUrl) in discoveryOptions.Services)
        {
            var clusterId = $"cluster-{moduleName.ToLowerInvariant()}";
            var routeId = $"route-{moduleName.ToLowerInvariant()}";

            clusters.Add(
                new Yarp.ReverseProxy.Configuration.ClusterConfig
                {
                    ClusterId = clusterId,
                    Destinations = new Dictionary<
                        string,
                        Yarp.ReverseProxy.Configuration.DestinationConfig
                    >
                    {
                        ["primary"] = new() { Address = baseUrl },
                    },
                    HealthCheck = new Yarp.ReverseProxy.Configuration.HealthCheckConfig
                    {
                        Active = new Yarp.ReverseProxy.Configuration.ActiveHealthCheckConfig
                        {
                            Enabled = true,
                            Interval = TimeSpan.FromSeconds(30),
                            Path = "/health/live",
                        },
                    },
                }
            );

            routes.Add(
                new Yarp.ReverseProxy.Configuration.RouteConfig
                {
                    RouteId = routeId,
                    ClusterId = clusterId,
                    Match = new Yarp.ReverseProxy.Configuration.RouteMatch
                    {
                        Path = $"/api/v{{version}}/{moduleName.ToLowerInvariant()}/{{**catch-all}}",
                    },
                }
            );
        }

        services.AddReverseProxy().LoadFromMemory(routes, clusters);

        return services;
    }

    /// <summary>
    /// Map YARP reverse proxy endpoints if running in Microservice mode.
    /// </summary>
    public static WebApplication UseGatewayConfiguration(
        this WebApplication app,
        IConfiguration configuration
    )
    {
        var archOptions = new ArchitectureOptions();
        configuration.GetSection(ArchitectureOptions.SectionName).Bind(archOptions);

        if (archOptions.IsMicroservice)
        {
            app.MapReverseProxy();
        }

        return app;
    }
}
