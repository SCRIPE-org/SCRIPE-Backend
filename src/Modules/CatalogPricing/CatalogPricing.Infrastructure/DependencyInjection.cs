using CatalogPricing.Application;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Domain.Interfaces;
using CatalogPricing.Infrastructure.BackgroundJobs;
using CatalogPricing.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence.Repositories;
using CatalogPricing.Infrastructure.Providers;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Infrastructure;

/// <summary>
/// CatalogPricing module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CatalogPricing module services
    /// </summary>
    public static IServiceCollection AddCatalogPricingModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddCatalogPricingApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            CatalogPricingDbContext,
            SqlServerCatalogPricingDbContext,
            OracleCatalogPricingDbContext,
            PostgreSqlCatalogPricingDbContext
        >(configuration, "CatalogPricing");

        // Register CatalogPricing context in the outbox processing registry
        services.AddOutboxProcessing<CatalogPricingDbContext>();

        // Register CatalogPricing context for durable idempotency receipts
        services.AddModuleReceiptContext<CatalogPricingDbContext>("CatalogPricing");

        // Register UnitOfWork for CatalogPricing context
        services.AddScoped<ICatalogPricingUnitOfWork, CatalogPricingUnitOfWork>();

        // Register repositories
        services.AddScoped<ICatalogItemRepository, CatalogItemRepository>();
        services.AddScoped<IOfferingRepository, OfferingRepository>();
        services.AddScoped<IResourceRentalOfferingRepository, ResourceRentalOfferingRepository>();
        services.AddScoped<IPriceBookRepository, PriceBookRepository>();
        services.AddScoped<IPriceBookVersionRepository, PriceBookVersionRepository>();
        services.AddScoped<IPriceEntryRepository, PriceEntryRepository>();
        services.AddScoped<IPricingRuleRepository, PricingRuleRepository>();
        services.AddScoped<ICustomerAgreementRateRepository, CustomerAgreementRateRepository>();
        services.AddScoped<IDiscountRuleRepository, DiscountRuleRepository>();
        services.AddScoped<ITaxCategoryRepository, TaxCategoryRepository>();
        services.AddScoped<IPriceQuoteRepository, PriceQuoteRepository>();
        services.AddScoped<IPriceQuoteLineRepository, PriceQuoteLineRepository>();
        services.AddScoped<IPriceQuoteOverrideRepository, PriceQuoteOverrideRepository>();
        services.AddScoped<IPriceSnapshotRepository, PriceSnapshotRepository>();
        services.AddScoped<IPriceSnapshotLineRepository, PriceSnapshotLineRepository>();
        services.AddScoped<
            Core.Application.Abstractions.ICatalogPricingContract,
            CatalogPricing.Infrastructure.Services.CatalogPricingContract
        >();
        services.AddScoped<
            Core.Application.Abstractions.Crm.ICatalogQuoteLookupReader,
            CatalogPricing.Infrastructure.Services.CatalogQuoteLookupReader
        >();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<CatalogPricingSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CatalogPricingSoftDeleteCleanupJob>()
        );

        services.AddScoped<PriceQuoteExpiryJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<PriceQuoteExpiryJob>());

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new CatalogPricingModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, CatalogPricingModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.CatalogPricingDevDataSeeder>();

        // Register permission + menu + feature providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, CatalogPricingPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, CatalogPricingMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, CatalogPricingFeatureProvider>();

        return services;
    }
}

/// <summary>
/// CatalogPricing module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class CatalogPricingModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("CatalogPricing", "/api/v1/catalog-pricing", "1.0");
    }
}
