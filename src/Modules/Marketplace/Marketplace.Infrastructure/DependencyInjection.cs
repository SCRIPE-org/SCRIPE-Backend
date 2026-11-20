using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Marketplace.Application;
using Marketplace.Application.Abstractions;
using Marketplace.Domain.Interfaces;
using Marketplace.Infrastructure.BackgroundJobs;
using Marketplace.Infrastructure.Persistence;
using Marketplace.Infrastructure.Persistence.Repositories;
using Marketplace.Infrastructure.Providers;
using Marketplace.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Marketplace.Infrastructure;

/// <summary>
/// Marketplace module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers all Marketplace module services: multi-provider DbContext, repositories,
    /// Unit of Work, background jobs, permission/menu/feature providers, and module seeder.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="configuration">Application configuration for database connection resolution.</param>
    public static IServiceCollection AddMarketplaceModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddMarketplaceApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            MarketplaceDbContext,
            SqlServerMarketplaceDbContext,
            OracleMarketplaceDbContext,
            PostgreSqlMarketplaceDbContext
        >(configuration, "Marketplace");

        // Register Marketplace context in the outbox processing registry
        services.AddOutboxProcessing<MarketplaceDbContext>();

        // Register Marketplace context for durable idempotency receipts
        services.AddModuleReceiptContext<MarketplaceDbContext>("Marketplace");

        // Register UnitOfWork for Marketplace context
        services.AddScoped<IMarketplaceUnitOfWork, MarketplaceUnitOfWork>();

        // Register Repositories
        services.AddScoped<IAppListingRepository, AppListingRepository>();
        services.AddScoped<IDeveloperProfileRepository, DeveloperProfileRepository>();
        services.AddScoped<IAppSubmissionRepository, AppSubmissionRepository>();
        services.AddScoped<IAppReviewRepository, AppReviewRepository>();
        services.AddScoped<IAppPurchaseRepository, AppPurchaseRepository>();
        services.AddScoped<IDeveloperPayoutRepository, DeveloperPayoutRepository>();
        services.AddScoped<
            IMarketplaceCommissionSettingsRepository,
            MarketplaceCommissionSettingsRepository
        >();
        services.AddScoped<Marketplace.Application.Services.MarketplaceCommissionRateResolver>();
        services.AddScoped<IAppCategoryRepository, AppCategoryRepository>();
        services.AddScoped<IAppPricingRepository, AppPricingRepository>();
        services.AddScoped<IAppReviewTaskRepository, AppReviewTaskRepository>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<ISecurityScanService, ManifestSecurityScanner>();

        services.AddScoped<MarketplaceSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<MarketplaceSoftDeleteCleanupJob>()
        );

        // H-04: Register payout batch job — monthly developer revenue aggregation
        services.AddScoped<PayoutBatchJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<PayoutBatchJob>());

        // H-04: Register install count aggregation job — daily analytics snapshots
        services.AddScoped<InstallCountAggregationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<InstallCountAggregationJob>()
        );

        // H-04: Register stale submission reminder job — reviewer SLA enforcement
        services.AddScoped<StaleSubmissionReminderJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<StaleSubmissionReminderJob>()
        );

        // Register module in the Module Registry (Commented out — business-deferred module)
        // services.AddSingleton<IModuleRegistration>(new MarketplaceModuleRegistration());

        // Register module seeder for schema migrations (catalog seeding gated while business-deferred)
        services.AddSingleton<IModuleSeeder, MarketplaceModuleSeeder>();
        // Dev data seeder commented out — business-deferred module (re-enable alongside providers & IModuleRegistration)
        // services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.MarketplaceDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup) (Commented out — business-deferred module)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        // services.AddSingleton<IModulePermissionProvider, MarketplacePermissionProvider>();
        // services.AddSingleton<IModuleMenuProvider, MarketplaceMenuProvider>();
        // services.AddSingleton<IModuleFeatureProvider, MarketplaceFeatureProvider>();

        return services;
    }
}

/// <summary>
/// Marketplace module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class MarketplaceModuleRegistration : IModuleRegistration
{
    /// <summary>Registers the Marketplace module in the global module registry with its base route and version.</summary>
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Marketplace", "/api/v1/marketplace", "1.0");
    }
}
