using Core.Application.Abstractions.Plugins;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Plugins.Application;
using Plugins.Application.Abstractions;
using Plugins.Domain.Interfaces;
using Plugins.Infrastructure.BackgroundJobs;
using Plugins.Infrastructure.Persistence;
using Plugins.Infrastructure.Persistence.Repositories;
using Plugins.Infrastructure.PluginHost;
using Plugins.Infrastructure.Providers;
using Plugins.Infrastructure.Services;

namespace Plugins.Infrastructure;

/// <summary>
/// Registers all Plugins infrastructure services: DbContext, repositories, plugin host,
/// background jobs, module providers, and startup seeder.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the complete Plugins module to the DI container including database,
    /// repositories, plugin host infrastructure, background jobs, and module providers.
    /// </summary>
    /// <param name="services">The service collection to extend.</param>
    /// <param name="configuration">Application configuration for database connection strings.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPluginsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddPluginsApplication();

        services.AddModuleMultiProviderDatabase<
            PluginsDbContext,
            SqlServerPluginsDbContext,
            OraclePluginsDbContext,
            PostgreSqlPluginsDbContext
        >(configuration, "Plugins");

        services.AddOutboxProcessing<PluginsDbContext>();

        services.AddModuleReceiptContext<PluginsDbContext>("Plugins");

        services.AddScoped<IPluginsUnitOfWork, PluginsUnitOfWork>();

        // Repositories
        services.AddScoped<IPluginDefinitionRepository, PluginDefinitionRepository>();
        services.AddScoped<IPluginVersionRepository, PluginVersionRepository>();
        services.AddScoped<IPluginInstallationRepository, PluginInstallationRepository>();
        services.AddScoped<IPluginDataStoreRepository, PluginDataStoreRepository>();
        services.AddScoped<IPluginExecutionLogRepository, PluginExecutionLogRepository>();
        services.AddScoped<
            IPluginWebhookSubscriptionRepository,
            PluginWebhookSubscriptionRepository
        >();
        services.AddScoped<IPluginApiKeyRepository, PluginApiKeyRepository>();

        // Plugin Host Infrastructure
        services.AddScoped<IPluginHost, Tier1PluginHost>();
        services.AddScoped<IPluginGateway, Tier2PluginGateway>();
        services.AddScoped<PluginSandbox>();
        services.AddScoped<PluginLifecycleManager>();

        // Plugin Token Service (generates signed JWTs for Tier 2 plugin authentication)
        services.AddSingleton<IPluginTokenService, PluginTokenService>();

        services
            .AddHttpClient(
                "PluginGateway",
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    client.DefaultRequestHeaders.Add("User-Agent", "SCRIPE-PluginGateway/1.0");
                }
            )
            .ConfigurePrimaryHttpMessageHandler(_ => SsrfSafeHttpClientHandlerFactory.Create());

        // Register HealthCheck Options
        services
            .AddOptions<PluginHealthCheckOptions>()
            .BindConfiguration(PluginHealthCheckOptions.SectionName);

        // Short-timeout, low-retry client used by the staggered health-check job (G9)
        services
            .AddHttpClient(
                "PluginHealthCheck",
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(6); // 5s check + 1s margin
                    client.DefaultRequestHeaders.Add("User-Agent", "SCRIPE-PluginHealthCheck/1.0");
                }
            )
            .ConfigurePrimaryHttpMessageHandler(_ => SsrfSafeHttpClientHandlerFactory.Create());

        // Background Jobs
        services.AddScoped<PluginsSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<PluginsSoftDeleteCleanupJob>()
        );

        services.AddScoped<PluginHealthCheckJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<PluginHealthCheckJob>());

        services.AddScoped<PluginDataCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<PluginDataCleanupJob>());

        // Module providers (Commented out — business-deferred module)
        // services.AddSingleton<IModulePermissionProvider, PluginsPermissionProvider>();
        // services.AddSingleton<IModuleMenuProvider, PluginsMenuProvider>();
        // services.AddSingleton<IModuleFeatureProvider, PluginsFeatureProvider>();

        // services.AddSingleton<IModuleRegistration>(new PluginsModuleRegistration());

        // Register startup seeder (applies schema migrations only while module is business-deferred)
        services.AddSingleton<IModuleSeeder, PluginsStartupSeeder>();
        // Dev data seeder commented out — business-deferred module (re-enable alongside providers & IModuleRegistration)
        // services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.PluginsDevDataSeeder>();

        return services;
    }
}

/// <summary>Registers the Plugins module endpoint with the global module registry.</summary>
internal sealed class PluginsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Plugins", "/api/v1/plugins", "1.0");
    }
}
