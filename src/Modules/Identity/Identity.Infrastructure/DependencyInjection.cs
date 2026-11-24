using Identity.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Identity.Infrastructure;

/// <summary>
/// Dependency injection registration extensions for the Identity infrastructure module.
/// </summary>
public static partial class DependencyInjection
{
    /// <summary>
    /// Registers Identity application services, multi-provider persistence, repositories,
    /// security services, authentication schemes, background jobs, and seeders.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configuration">Application configuration root.</param>
    /// <param name="environment">Current host environment.</param>
    /// <returns>The updated service collection for chaining.</returns>
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        // NOTE: Core infrastructure is registered independently in Program.cs via AddCoreInfrastructure().
        services.AddIdentityApplication();

        services.AddIdentityPersistence(configuration);
        services.AddIdentityRepositories();
        services.AddIdentityServicesAndJobs(configuration);
        services.AddIdentityComplianceServices();
        services.AddIdentityAuthentication(configuration, environment);
        services.AddIdentityProvidersAndSeeders();
        AddIdentityCrmIntegrations(services);

        return services;
    }
}
