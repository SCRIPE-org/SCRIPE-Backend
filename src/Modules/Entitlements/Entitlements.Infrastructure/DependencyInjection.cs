// FILE-EXCEPTION: file length

using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Abstractions.Seeding;
using Core.Application.Documents;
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
using Entitlements.Infrastructure.Payment;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Persistence.Seeding;
using Entitlements.Infrastructure.Providers;
using Entitlements.Infrastructure.Reporting;
using Entitlements.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
        // Register Application services (mapping rules)
        // Webhook event catalog is registered post-build via InitializeEntitlementsWebhookEvents()
        services.AddEntitlementsApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            EntitlementsDbContext,
            SqlServerEntitlementsDbContext,
            OracleEntitlementsDbContext,
            PostgreSqlEntitlementsDbContext
        >(configuration, "Entitlements");

        // Register Entitlements context in the outbox processing registry
        services.AddOutboxProcessing<EntitlementsDbContext>();

        // Register Entitlements context for durable idempotency receipts
        services.AddModuleReceiptContext<EntitlementsDbContext>("Entitlements");

        // Register UnitOfWork for Entitlements context
        services.AddScoped<IEntitlementsUnitOfWork, EntitlementsUnitOfWork>();

        // ── Repositories ──
        services.AddScoped<IFeatureRepository, FeatureRepository>();
        services.AddScoped<IEditionRepository, EditionRepository>();
        services.AddScoped<IEditionCategoryRepository, EditionCategoryRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IFeatureOverrideRepository, FeatureOverrideRepository>();
        services.AddScoped<ITrialSnapshotRepository, TrialSnapshotRepository>();
        services.AddScoped<IQuotaCounterRepository, QuotaCounterRepository>();
        services.AddScoped<ITrialNotificationRepository, TrialNotificationRepository>();
        services.AddScoped<IDunningNotificationRepository, DunningNotificationRepository>();
        services.AddScoped<IEditionPriceRepository, EditionPriceRepository>();
        services.AddScoped<IOverrideCostRepository, OverrideCostRepository>();
        services.AddScoped<IEditionPromotionRepository, EditionPromotionRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IPaymentTransactionRepository, PaymentTransactionRepository>();
        services.AddScoped<IRecurringBillingAttemptRepository, RecurringBillingAttemptRepository>();
        services.AddScoped<IOperationalAlertRepository, OperationalAlertRepository>();

        // ── Onboarding Engine ──
        services.AddScoped<IOnboardingQuestionRepository, OnboardingQuestionRepository>();
        services.AddScoped<IRecommendationRuleRepository, RecommendationRuleRepository>();
        services.AddScoped<ISignupSessionAnswerRepository, SignupSessionAnswerRepository>();

        // ── Signup Welcome + Trust Content ──
        services.AddScoped<ISignupWelcomeContentRepository, SignupWelcomeContentRepository>();
        services.AddScoped<ISignupTrustMarkRepository, SignupTrustMarkRepository>();
        services.AddScoped<ISignupCustomerLogoRepository, SignupCustomerLogoRepository>();
        services.AddScoped<ISignupContentSettingsRepository, SignupContentSettingsRepository>();

        // ── Billing Checkout ──
        services.AddScoped<IPendingSignupSessionRepository, PendingSignupSessionRepository>();
        services.AddScoped<IStripeEventLogRepository, StripeEventLogRepository>();
        services.AddScoped<IPaymobEventLogRepository, PaymobEventLogRepository>();
        services.AddScoped<IStripeCheckoutService, StripeCheckoutService>();

        // ── Onboarding Answer Options ──
        services.AddScoped<IOnboardingAnswerOptionRepository, OnboardingAnswerOptionRepository>();

        // ── Tier 2: Customer Account Subscription System ──
        services.AddScoped<ITenantPlanRepository, TenantPlanRepository>();
        services.AddScoped<
            ICustomerAccountSubscriptionRepository,
            CustomerAccountSubscriptionRepository
        >();
        services.AddScoped<ITenantFeatureDefinitionRepository, TenantFeatureDefinitionRepository>();
        services.AddScoped<ITenantPlanPromotionRepository, TenantPlanPromotionRepository>();

        // ── Stripe Connect & Tenant Gateways ──
        services.AddScoped<ITenantStripeAccountRepository, TenantStripeAccountRepository>();
        services.AddScoped<ITenantPaymentGatewayRepository, TenantPaymentGatewayRepository>();
        services.AddScoped<IPlatformCommissionRepository, PlatformCommissionRepository>();
        services.AddScoped<IConnectPlatformSettingsRepository, ConnectPlatformSettingsRepository>();
        services.AddScoped<IConnectCommissionRateResolver, ConnectCommissionRateResolver>();

        // ── Post-Billing Commission System (PayPal/Paymob Tier 2) ──
        services.AddScoped<ICommissionLedgerRepository, CommissionLedgerRepository>();
        services.AddScoped<ICommissionInvoiceRepository, CommissionInvoiceRepository>();
        services.AddScoped<ICommissionChargeAttemptRepository, CommissionChargeAttemptRepository>();
        services.AddScoped<IGatewayPriceMappingRepository, GatewayPriceMappingRepository>();

        // ── WebhookOrchestrator (shared gateway processing pipeline) ──
        services.AddScoped<IWebhookOrchestrator, WebhookOrchestrator>();

        // ── Revenue Analytics ──
        services.AddScoped<IAnalyticsSnapshotRepository, AnalyticsSnapshotRepository>();
        services.AddScoped<
            IAnalyticsReportPreferenceRepository,
            AnalyticsReportPreferenceRepository
        >();

        // UserFeatureChecker: Scoped — resolves Tier 2 feature access per request.
        // Replaces the Core NoOpUserFeatureChecker when Entitlements module is loaded.
        services.AddScoped<IUserFeatureChecker, UserFeatureCheckerService>();

        // ── Services ──
        // ConditionMatcher: Singleton — pure stateless service, no infrastructure dependencies.
        // Used by user recommendation rules to evaluate RecommendationRule.ConditionJson.
        services.AddSingleton<IConditionMatcher, ConditionMatcherService>();

        // OnboardingRecommendationScorer: Singleton — pure, stateless, data-driven scorer.
        // Computes score = scaleFit + priorityCoverage from the seeded catalog (no DB access).
        services.AddSingleton<IOnboardingRecommendationScorer, OnboardingRecommendationScorer>();

        // FeatureCache: Singleton (same lifetime as UserPermissionCache)
        services.AddSingleton<FeatureCache>();
        services.AddSingleton<IFeatureCache>(sp => sp.GetRequiredService<FeatureCache>());
        services.AddSingleton<Core.Application.Caching.ITenantFeatureCacheInvalidator>(sp =>
            sp.GetRequiredService<FeatureCache>()
        );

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

        // FallbackDowngradeService: Scoped — shared fallback downgrade logic (ARCH-02)
        services.AddScoped<IFallbackDowngradeService, FallbackDowngradeService>();

        // SubscriptionPricingSummary: Scoped — REPLACES Core NoOp for tenant pricing data
        // Same pattern as IFeatureChecker: provides pricing data to Identity module
        services.AddScoped<ISubscriptionPricingSummary, SubscriptionPricingSummaryImpl>();

        // SubscriptionDashboardProvider: Scoped — REPLACES Core NoOp for dashboard KPIs
        services.AddScoped<ISubscriptionDashboardProvider, SubscriptionDashboardProviderImpl>();

        // SubscriptionStatusProvider: Scoped — provides subscription status + grace period info to Identity
        services.AddScoped<ISubscriptionStatusProvider, SubscriptionStatusProvider>();

        // Public Edition Provider: Scoped — REPLACES Core NoOp for signup plan picker.
        // Provides public-facing editions with pricing to the Auth signup controller.
        services.AddScoped<IPublicEditionProvider, PublicEditionProvider>();

        // Tenant Subscription Manager: Scoped — REPLACES direct cross-module reference to AssignEditionCommand
        services.AddScoped<ITenantSubscriptionManager, TenantSubscriptionManager>();

        // Register soft-delete cleanup background job
        services.AddScoped<EntitlementsSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<EntitlementsSoftDeleteCleanupJob>()
        );

        // Register trial reconciliation background job
        services.AddScoped<SubscriptionReconciliationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<SubscriptionReconciliationJob>()
        );

        services.AddScoped<QuotaLeaseExpiryCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<QuotaLeaseExpiryCleanupJob>()
        );

        // Register trial notification background job (IAutoRegisteredJob — managed by BackgroundJobsConfiguration)
        services.AddScoped<TrialNotificationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<TrialNotificationJob>());

        // Register dunning notification background job (IAutoRegisteredJob — managed by BackgroundJobsConfiguration)
        services.AddScoped<DunningNotificationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<DunningNotificationJob>()
        );

        // Register edition rollout background job (IAutoRegisteredJob — managed by BackgroundJobsConfiguration)
        services.AddScoped<EditionRolloutJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<EditionRolloutJob>());

        // Register promo reconcile background job — nightly 02:30 UTC, syncs Pending/Failed promos to Stripe
        services.AddScoped<PromoReconcileJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<PromoReconcileJob>());

        // Register signup reconciliation sweep — every 15 min, recovers paid signups missed by webhooks (R1)
        services.AddScoped<SignupReconciliationSweepJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<SignupReconciliationSweepJob>()
        );

        // Register direct pending-signup checkout recovery sweep
        services.AddScoped<PendingSignupSessionRecoveryJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<PendingSignupSessionRecoveryJob>()
        );

        // Register Tier 2 customer account subscription reconciliation job (IAutoRegisteredJob — managed by BackgroundJobsConfiguration)
        services.AddScoped<CustomerAccountSubscriptionReconciliationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CustomerAccountSubscriptionReconciliationJob>()
        );

        // Register analytics background jobs (IAutoRegisteredJob — managed by BackgroundJobsConfiguration)
        services.AddScoped<AnalyticsSnapshotJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<AnalyticsSnapshotJob>());
        services.AddScoped<TenantHealthScoreJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<TenantHealthScoreJob>());
        services.AddScoped<AnalyticsReportJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<AnalyticsReportJob>());

        // ── Post-Billing Commission Background Jobs ──
        // CommissionInvoicingJob: 1st of month at 02:00 UTC — rolls up unbilled commissions into invoices
        services.AddScoped<CommissionInvoicingJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CommissionInvoicingJob>()
        );
        // CommissionAutoChargeJob: daily at 06:00 UTC — retries failed charges + threshold check
        services.AddScoped<CommissionAutoChargeJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CommissionAutoChargeJob>()
        );
        // CommissionChargeReconciliationJob: every 10 minutes — resolves uncertain provider outcomes
        services.AddScoped<CommissionChargeReconciliationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CommissionChargeReconciliationJob>()
        );
        // PaymobRecurringBillingJob: daily at 04:00 UTC — charges saved Paymob card tokens
        services.AddScoped<PaymobRecurringBillingJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<PaymobRecurringBillingJob>()
        );

        // ── Downgrade Pre-Validation ──
        services.AddScoped<IDowngradeImpactValidator, DowngradeImpactValidator>();
        services.AddScoped<IOverflowPolicyExecutor, OverflowPolicyExecutor>();

        // ── Reporting Dataset Providers ──
        services.AddScoped<
            IReportDatasetProvider,
            EntitlementsSubscriptionsReportDatasetProvider
        >();
        services.AddScoped<IReportDatasetProvider, EntitlementsAnalyticsReportDatasetProvider>();

        // ── QR Code Service ──
        services.AddSingleton<IQrCodeService, QrCodeService>();

        // ── Payment Gateways (Multi-Gateway Architecture) ──
        // Global gateway config
        services.Configure<PaymentGatewaySettings>(
            configuration.GetSection(PaymentGatewaySettings.SectionName)
        );

        services.AddScoped<ITenantGatewayReadiness, TenantGatewayReadiness>();

        // Stripe (keyed service)
        services.Configure<StripeSettings>(configuration.GetSection(StripeSettings.SectionName));
        services.AddKeyedScoped<IPaymentGateway, StripePaymentGateway>("Stripe");

        // PayPal (keyed service)
        services.Configure<PayPalSettings>(configuration.GetSection(PayPalSettings.SectionName));
        // H-04: Add IMemoryCache for PayPal OAuth token caching (avoids redundant token fetches)
        services.AddMemoryCache();
        services.AddHttpClient<PayPalHttpClient>();
        services.AddKeyedScoped<IPaymentGateway, PayPalPaymentGateway>("PayPal");

        // Paymob (keyed service)
        services.Configure<PaymobSettings>(configuration.GetSection(PaymobSettings.SectionName));
        services.AddHttpClient<PaymobHttpClient>();
        services.AddKeyedScoped<IPaymentGateway, PaymobPaymentGateway>("Paymob");

        // PaymobPlatformCharger: background-job-safe charger using platform API key (no tenant context).
        // Registered as a typed HTTP client singleton so auth token is cached across job runs.
        services.AddHttpClient<PaymobPlatformCharger>();
        services.AddScoped<IPaymobRecurringChargeClient>(sp =>
            sp.GetRequiredService<PaymobPlatformCharger>()
        );

        // Durable commission charging. Provider remains pinned for each attempt.
        services.AddScoped<ICommissionStripeChargeClient, CommissionStripeChargeClient>();
        services.AddScoped<ICommissionChargeGateway, PaymobCommissionChargeGateway>();
        services.AddScoped<ICommissionChargeGateway, StripeCommissionChargeGateway>();
        services.AddScoped<ICommissionChargeProcessor, CommissionChargeProcessor>();
        services.AddScoped<CommissionInvoiceNotificationService>();
        services.AddScoped<CommissionInvoiceEnforcementService>();

        // Multi-gateway resolver
        services.AddScoped<IPaymentGatewayResolver, PaymentGatewayResolver>();
        services.AddScoped<ITenantPaymentGatewayContext, TenantPaymentGatewayContext>();

        // Backward compatibility: single IPaymentGateway resolves to the default gateway
        services.AddScoped<IPaymentGateway>(sp =>
            sp.GetRequiredService<IPaymentGatewayResolver>()
                .Resolve(sp.GetRequiredService<IPaymentGatewayResolver>().DefaultGatewayType)
        );

        // Stripe Connect service (Express account lifecycle)
        services.AddScoped<IStripeConnectService, StripeConnectService>();

        // Stripe Platform service (platform account mirror dashboard)
        services.AddScoped<IStripePlatformService, StripePlatformService>();

        // Stripe Catalog Sync service — syncs promotions to Stripe Coupons + Promotion Codes (R12)
        services.AddScoped<IStripeCatalogSyncService, StripeCatalogSyncService>();

        // M-05: Set Stripe API key once at startup (thread-safe) instead of per-instance in constructor
        var stripeKey = configuration.GetSection(StripeSettings.SectionName)["SecretKey"];
        if (!string.IsNullOrWhiteSpace(stripeKey))
        {
            Stripe.StripeConfiguration.ApiKey = stripeKey;
        }

        // L-05: Validate StripeSettings URLs at startup — warn if localhost in non-Development
        var stripeSection = configuration.GetSection(StripeSettings.SectionName);
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Production";
        if (!environment.Equals("Development", StringComparison.OrdinalIgnoreCase))
        {
            var urlFields = new[] { "SuccessUrl", "CancelUrl", "PortalReturnUrl" };
            foreach (var field in urlFields)
            {
                var url = stripeSection[field];
                if (
                    !string.IsNullOrEmpty(url)
                    && url.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                )
                {
                    // Use Console.Error since ILogger is not available during DI configuration
                    Console.Error.WriteLine(
                        $"[WARNING] Stripe:{field} contains 'localhost' ({url}). "
                            + $"This should be updated to a production URL in {environment} environment."
                    );
                }
            }

            // Validate PayPal redirect URLs
            var paypalSection = configuration.GetSection(PayPalSettings.SectionName);
            foreach (var field in new[] { "SuccessUrl", "CancelUrl" })
            {
                var url = paypalSection[field];
                if (
                    !string.IsNullOrEmpty(url)
                    && url.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                )
                {
                    Console.Error.WriteLine(
                        $"[WARNING] PayPal:{field} contains 'localhost' ({url}). "
                            + $"This should be updated to a production URL in {environment} environment."
                    );
                }
            }

            // Validate Paymob redirect URLs
            var paymobSection = configuration.GetSection(PaymobSettings.SectionName);
            foreach (var field in new[] { "SuccessUrl", "CancelUrl" })
            {
                var url = paymobSection[field];
                if (
                    !string.IsNullOrEmpty(url)
                    && url.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                )
                {
                    Console.Error.WriteLine(
                        $"[WARNING] Paymob:{field} contains 'localhost' ({url}). "
                            + $"This should be updated to a production URL in {environment} environment."
                    );
                }
            }
        }

        // Register startup seeder (orchestrated via DatabaseSeeder / IModuleSeeder)
        services.AddSingleton<IModuleSeeder, EntitlementsStartupSeeder>();

        // Register Entitlements Dev Data Seeder
        services.AddScoped<IModuleDevDataSeeder, EntitlementsDevDataSeeder>();

        // Register module-level permission, menu, and feature providers (discovered by DatabaseSeeder / FeatureSeeder)
        services.AddSingleton<IModulePermissionProvider, EntitlementsPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, EntitlementsMenuProvider>();
        // EntitlementsFeatureProvider  → Entitlements.* + Compliance.* features
        services.AddSingleton<IModuleFeatureProvider, EntitlementsFeatureProvider>();
        // SportsOperationsPacksFeatureProvider → Venue.* / Academy.* / FootballIntelligence.* capability packs
        services.AddSingleton<IModuleFeatureProvider, SportsOperationsPacksFeatureProvider>();

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new EntitlementsModuleRegistration());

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
