using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Integrations.Application;
using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Integrations.Infrastructure.BackgroundJobs;
using Integrations.Infrastructure.Persistence;
using Integrations.Infrastructure.Persistence.Repositories;
using Integrations.Infrastructure.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Integrations.Infrastructure;

/// <summary>
/// Integrations module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Integrations module services
    /// </summary>
    public static IServiceCollection AddIntegrationsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddIntegrationsApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            IntegrationsDbContext,
            SqlServerIntegrationsDbContext,
            OracleIntegrationsDbContext,
            PostgreSqlIntegrationsDbContext
        >(configuration, "Integrations");

        // Register Integrations context in the outbox processing registry
        services.AddOutboxProcessing<IntegrationsDbContext>();

        // Register Integrations context for durable idempotency receipts
        services.AddModuleReceiptContext<IntegrationsDbContext>("Integrations");

        // Register UnitOfWork for Integrations context and bind IWebhookUnitOfWork unconditionally
        // so ambient IUnitOfWork registrations from other modules (e.g., Identity) never hijack webhooks.
        services.AddScoped<IntegrationsUnitOfWork>();
        services.AddScoped<IIntegrationsUnitOfWork>(sp =>
            sp.GetRequiredService<IntegrationsUnitOfWork>()
        );
        services.RemoveAll<IWebhookUnitOfWork>();
        services.AddScoped<IWebhookUnitOfWork>(sp =>
            sp.GetRequiredService<IntegrationsUnitOfWork>()
        );

        // Register repositories
        services.AddScoped<IActiveApiKeyCountReader, ActiveApiKeyCountReader>();
        services.AddScoped<IIntegrationRepository, IntegrationRepository>();
        services.AddScoped<
            Core.Domain.Abstractions.IWebhookRepository,
            Integrations.Infrastructure.Persistence.Repositories.WebhookRepository
        >();
        services.TryAddSingleton<
            Core.Application.Abstractions.IWebhookSecretProtector,
            Core.Infrastructure.Security.AesGcmWebhookSecretProtector
        >();
        services.AddScoped<IRepository<ApiKey, Guid>>(sp => new Repository<ApiKey, Guid>(
            sp.GetRequiredService<IntegrationsDbContext>()
        ));

        services.AddScoped<IRepository<ApiKeyUsageLog, Guid>>(sp => new Repository<
            ApiKeyUsageLog,
            Guid
        >(sp.GetRequiredService<IntegrationsDbContext>()));

        services.AddScoped<IRepository<ApiKeyDailyStats, Guid>>(sp => new Repository<
            ApiKeyDailyStats,
            Guid
        >(sp.GetRequiredService<IntegrationsDbContext>()));

        services.AddScoped<IRepository<ApiKeyScopeChangeLog, Guid>>(sp => new Repository<
            ApiKeyScopeChangeLog,
            Guid
        >(sp.GetRequiredService<IntegrationsDbContext>()));
        services.AddScoped<IApiKeyReadRepository, ApiKeyReadRepository>();
        services.AddScoped<IApiKeyInsightsRepository, ApiKeyInsightsRepository>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<IntegrationsSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<IntegrationsSoftDeleteCleanupJob>()
        );

        // Register new API Key background jobs (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<ApiKeyStatsAggregatorJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<ApiKeyStatsAggregatorJob>()
        );

        services.AddScoped<ApiKeyUsageLogCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<ApiKeyUsageLogCleanupJob>()
        );

        services.AddScoped<ApiKeyQuotaResetJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<ApiKeyQuotaResetJob>());

        services.AddScoped<ApiKeyQuotaAlertJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<ApiKeyQuotaAlertJob>());

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new IntegrationsModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, IntegrationsModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.IntegrationsDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, IntegrationsPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, IntegrationsMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, IntegrationsFeatureProvider>();

        return services;
    }
}

/// <summary>
/// Integrations module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class IntegrationsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Integrations", "/api/v1/integrations", "1.0");
    }
}
