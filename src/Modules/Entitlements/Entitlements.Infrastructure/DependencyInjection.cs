using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Entitlements.Application;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Entitlements.Infrastructure;

/// <summary>
/// Entitlements module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Entitlements module services
    /// </summary>
    public static IServiceCollection AddEntitlementsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (resolvers, AutoMapper profiles)
        services.AddEntitlementsApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            EntitlementsDbContext,
            SqlServerEntitlementsDbContext,
            OracleEntitlementsDbContext,
            PostgreSqlEntitlementsDbContext
        >(configuration, "Entitlements");

        // Register UnitOfWork for Entitlements context
        services.AddScoped<IEntitlementsUnitOfWork, EntitlementsUnitOfWork>();

        // ── Repositories ──
        services.AddScoped<IFeatureRepository, FeatureRepository>();
        services.AddScoped<IEditionRepository, EditionRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IFeatureOverrideRepository, FeatureOverrideRepository>();
        services.AddScoped<ITrialSnapshotRepository, TrialSnapshotRepository>();
        services.AddScoped<IQuotaCounterRepository, QuotaCounterRepository>();
        services.AddScoped<ITrialNotificationRepository, TrialNotificationRepository>();
        services.AddScoped<IEditionPriceRepository, EditionPriceRepository>();
        services.AddScoped<IOverrideCostRepository, OverrideCostRepository>();
        services.AddScoped<IEditionPromotionRepository, EditionPromotionRepository>();

        // ── Services ──
        // FeatureCache: Singleton (same lifetime as AdminPermissionCache)
        services.AddSingleton<FeatureCache>();
        services.AddSingleton<IFeatureCache>(sp => sp.GetRequiredService<FeatureCache>());

        // FeatureChecker: Singleton — REPLACES the Core NoOpFeatureChecker
        // This is the key registration: when the Entitlements module is loaded,
        // the real FeatureChecker replaces the no-op default from Core.
        services.AddSingleton<IFeatureChecker, FeatureChecker>();

        // QuotaCounterService: Singleton — REPLACES the Core NoOpQuotaCounterService
        // Backs quota counter operations against the QuotaCounter table.
        services.AddSingleton<IQuotaCounterService, QuotaCounterService>();

        // QuotaCounterProvisioner: Singleton — provisions QuotaCounter rows on subscription assign/change
        services.AddSingleton<IQuotaCounterProvisioner, QuotaCounterProvisioner>();

        // ── Pricing Services ──
        // SubscriptionPricingService: Scoped — calculates pricing for subscriptions
        services.AddScoped<ISubscriptionPricingService, SubscriptionPricingService>();

        // SubscriptionPricingSummary: Scoped — REPLACES Core NoOp for tenant pricing data
        // Same pattern as IFeatureChecker: provides pricing data to Identity module
        services.AddScoped<ISubscriptionPricingSummary, SubscriptionPricingSummaryImpl>();

        // SubscriptionDashboardProvider: Scoped — REPLACES Core NoOp for dashboard KPIs
        services.AddScoped<ISubscriptionDashboardProvider, SubscriptionDashboardProviderImpl>();

        // Register soft-delete cleanup background job
        services.AddScoped<EntitlementsSoftDeleteCleanupJob>();

        // Register trial reconciliation background job
        services.AddScoped<SubscriptionReconciliationJob>();

        // Register trial notification background job
        services.AddHostedService<TrialNotificationJob>();

        // Register edition rollout background job
        services.AddHostedService<EditionRolloutJob>();

        // ── Downgrade Pre-Validation ──
        services.AddScoped<IDowngradeImpactValidator, DowngradeImpactValidator>();
        services.AddScoped<IOverflowPolicyExecutor, OverflowPolicyExecutor>();

        // ── Export Service ──
        services.AddScoped<ISubscriptionExportService, SubscriptionExportService>();

        // Register startup seeder (FeatureSeeder)
        services.AddHostedService<EntitlementsStartupSeeder>();

        // ── Phase 2: Multi-Provider Payment Gateway ──

        // Bind unified payment configuration from appsettings.json
        services.Configure<PaymentSettings>(configuration.GetSection(PaymentSettings.SectionName));

        // Legacy: keep StripeSettings binding for backward compatibility
        services.Configure<StripeSettings>(configuration.GetSection(StripeSettings.SectionName));

        // Register all payment gateway providers as keyed services
        services.AddKeyedScoped<IPaymentGateway, ManualPaymentGateway>(nameof(PaymentProvider.Manual));
        services.AddKeyedScoped<IPaymentGateway, StripePaymentGateway>(nameof(PaymentProvider.Stripe));
        services.AddKeyedScoped<IPaymentGateway, PayPalPaymentGateway>(nameof(PaymentProvider.PayPal));
        services.AddKeyedScoped<IPaymentGateway, PaymobPaymentGateway>(nameof(PaymentProvider.Paymob));

        // Payment Gateway Factory: resolves provider from config
        services.AddScoped<IPaymentGatewayFactory, PaymentGatewayFactory>();

        // Default IPaymentGateway: resolved via factory for backward compatibility
        services.AddScoped<IPaymentGateway>(sp =>
            sp.GetRequiredService<IPaymentGatewayFactory>().Create());

        // Stripe Connect: Connected account management
        services.AddScoped<IConnectedAccountService, StripeConnectedAccountService>();

        // Webhook handler: idempotent event processing
        services.AddScoped<StripeWebhookHandler>();

        // Commission Service: platform fee calculation
        services.AddScoped<ICommissionService, CommissionService>();

        // User Feature Checker: Tier 2 feature gating
        services.AddSingleton<IUserFeatureChecker, UserFeatureChecker>();

        // ── Phase 2: Invoice & Billing Services ──

        // Invoice generation service
        services.AddScoped<InvoiceGenerationService>();

        // Dunning engine: processes overdue invoices every 4 hours
        services.AddHostedService<DunningBackgroundJob>();

        // Usage metering: flushes counters every 15 minutes
        services.AddHostedService<UsageMeteringFlushJob>();

        // Module Feature Registry: seeds feature definitions at startup
        services.AddHostedService<ModuleFeatureRegistryService>();

        // Register module feature providers
        services.AddSingleton<IModuleFeatureProvider, EntitlementsModuleFeatureProvider>();

        // ── Phase 2: Pipeline Behaviors ──

        // User-level feature gating (Tier 2): checks IRequireUserFeature commands
        services.AddTransient(
            typeof(MediatR.IPipelineBehavior<,>),
            typeof(Entitlements.Application.Behaviors.UserFeatureCheckBehavior<,>));

        // ── Phase 2: Usage Metering ──

        // Database-backed metering service (Redis-backed counters + DB persistence)
        services.AddScoped<IMeteringService, DatabaseMeteringService>();

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new EntitlementsModuleRegistration());

        // Register module seeder for CLI seed command (nexora db seed)
        services.AddSingleton<IModuleSeeder, EntitlementsModuleSeeder>();

        return services;
    }
}

/// <summary>
/// Entitlements module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class EntitlementsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Entitlements", "/api/v1/features", "1.0");
    }
}
