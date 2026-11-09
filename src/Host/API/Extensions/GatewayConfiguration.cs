using Core.Infrastructure.Architecture;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.Extensions;

/// <summary>
/// YARP reverse proxy gateway configuration.
/// Gateway is an explicit server role: MODULE_NAME=Gateway plus Architecture:Mode=Microservice.
/// Other server roles must not map reverse proxy endpoints just because the architecture mode is Microservice.
/// </summary>
public static class GatewayConfiguration
{
    /// <summary>
    /// Add YARP gateway services only for the explicit Gateway server role.
    /// </summary>
    public static IServiceCollection AddGatewayConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var discoveryOptions = new ServiceDiscoveryOptions();
        configuration.GetSection(ServiceDiscoveryOptions.SectionName).Bind(discoveryOptions);

        if (!ShouldEnableGateway(configuration, discoveryOptions))
        {
            return services;
        }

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
    /// Map YARP reverse proxy endpoints only for the explicit Gateway server role.
    /// </summary>
    public static WebApplication UseGatewayConfiguration(
        this WebApplication app,
        IConfiguration configuration
    )
    {
        var discoveryOptions = new ServiceDiscoveryOptions();
        configuration.GetSection(ServiceDiscoveryOptions.SectionName).Bind(discoveryOptions);

        if (ShouldEnableGateway(configuration, discoveryOptions))
        {
            app.MapReverseProxy();
        }

        return app;
    }

    internal static bool ShouldEnableGateway(
        IConfiguration configuration,
        ServiceDiscoveryOptions? discoveryOptions = null
    )
    {
        var archOptions = new ArchitectureOptions();
        configuration.GetSection(ArchitectureOptions.SectionName).Bind(archOptions);

        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");
        if (
            !archOptions.IsMicroservice
            || !string.Equals(moduleName, "Gateway", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        discoveryOptions ??= new ServiceDiscoveryOptions();
        if (discoveryOptions.Services.Count == 0)
        {
            configuration.GetSection(ServiceDiscoveryOptions.SectionName).Bind(discoveryOptions);
        }

        return discoveryOptions.Services.Count > 0;
    }
}
