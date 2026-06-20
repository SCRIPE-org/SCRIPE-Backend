
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence;

/// <summary>
/// Entitlements module database context.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// </summary>
public abstract class EntitlementsDbContext : BaseDbContext
{
    public EntitlementsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// Override schema - null means use provider default (dbo for SQL Server).
    /// </summary>
    protected override string? Schema => null;

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<Feature> Features => Set<Feature>();
    public DbSet<Edition> Editions => Set<Edition>();
    public DbSet<EditionCategory> EditionCategories => Set<EditionCategory>();
    public DbSet<EditionFeature> EditionFeatures => Set<EditionFeature>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<TenantFeatureOverride> TenantFeatureOverrides => Set<TenantFeatureOverride>();
    public DbSet<TrialSnapshot> TrialSnapshots => Set<TrialSnapshot>();
    public DbSet<QuotaCounter> QuotaCounters => Set<QuotaCounter>();
    public DbSet<TrialNotification> TrialNotifications => Set<TrialNotification>();
    public DbSet<EditionVersion> EditionVersions => Set<EditionVersion>();
    public DbSet<EditionPrice> EditionPrices => Set<EditionPrice>();
    public DbSet<OverrideCostAdjustment> OverrideCostAdjustments => Set<OverrideCostAdjustment>();
    public DbSet<EditionPromotion> EditionPromotions => Set<EditionPromotion>();
    public DbSet<PromotionRedemption> PromotionRedemptions => Set<PromotionRedemption>();
    public DbSet<OperationalAlert> OperationalAlerts => Set<OperationalAlert>();
    public DbSet<PlatformLead> PlatformLeads => Set<PlatformLead>();
    public DbSet<LeadActivity> LeadActivities => Set<LeadActivity>();
    public DbSet<LeadCommunicationLog> LeadCommunicationLogs => Set<LeadCommunicationLog>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<DunningNotification> DunningNotifications => Set<DunningNotification>();

    // ── Tier 2: User Subscription System ──
    public DbSet<TenantPlan> TenantPlans => Set<TenantPlan>();
    public DbSet<TenantPlanFeature> TenantPlanFeatures => Set<TenantPlanFeature>();
    public DbSet<UserSubscription> UserSubscriptions => Set<UserSubscription>();
    public DbSet<TenantFeatureDefinition> TenantFeatureDefinitions => Set<TenantFeatureDefinition>();
    public DbSet<TenantPlanPrice> TenantPlanPrices => Set<TenantPlanPrice>();
    public DbSet<TenantPlanVersion> TenantPlanVersions => Set<TenantPlanVersion>();
    public DbSet<TenantPlanPromotion> TenantPlanPromotions => Set<TenantPlanPromotion>();

    // ── Stripe Connect & Tenant Gateways ──
    public DbSet<TenantStripeAccount> TenantStripeAccounts => Set<TenantStripeAccount>();
    public DbSet<TenantPaymentGateway> TenantPaymentGateways => Set<TenantPaymentGateway>();
    public DbSet<PlatformCommission> PlatformCommissions => Set<PlatformCommission>();
    public DbSet<ConnectPlatformSettings> ConnectPlatformSettings => Set<ConnectPlatformSettings>();

    // ── Revenue Analytics ──
    public DbSet<AnalyticsSnapshot> AnalyticsSnapshots => Set<AnalyticsSnapshot>();
    public DbSet<AnalyticsReportPreference> AnalyticsReportPreferences => Set<AnalyticsReportPreference>();

    // ── Post-Billing Commission System (PayPal/Paymob Tier 2) ──
    public DbSet<CommissionLedgerEntry> CommissionLedgerEntries => Set<CommissionLedgerEntry>();
    public DbSet<CommissionInvoice> CommissionInvoices => Set<CommissionInvoice>();
    public DbSet<CommissionChargeAttempt> CommissionChargeAttempts => Set<CommissionChargeAttempt>();
    public DbSet<GatewayPriceMapping> GatewayPriceMappings => Set<GatewayPriceMapping>();

    // ── Onboarding Engine ──
    public DbSet<OnboardingQuestion> OnboardingQuestions => Set<OnboardingQuestion>();
    public DbSet<OnboardingAnswerOption> OnboardingAnswerOptions => Set<OnboardingAnswerOption>();
    public DbSet<OnboardingAnswerOptionCondition> OnboardingAnswerOptionConditions =>
        Set<OnboardingAnswerOptionCondition>();
    public DbSet<RecommendationRule> RecommendationRules => Set<RecommendationRule>();
    public DbSet<SignupSessionAnswer> SignupSessionAnswers => Set<SignupSessionAnswer>();

    // ── Signup Welcome + Trust Content ──
    public DbSet<SignupWelcomeContent> SignupWelcomeContents => Set<SignupWelcomeContent>();
    public DbSet<SignupTrustMark> SignupTrustMarks => Set<SignupTrustMark>();
    public DbSet<SignupCustomerLogo> SignupCustomerLogos => Set<SignupCustomerLogo>();
    public DbSet<SignupContentSettings> SignupContentSettings => Set<SignupContentSettings>();

    // ── Billing Checkout ──
    public DbSet<StripeEventLog> StripeEventLogs => Set<StripeEventLog>();
    public DbSet<PaymobEventLog> PaymobEventLogs => Set<PaymobEventLog>();
    public DbSet<PendingSignupSession> PendingSignupSessions => Set<PendingSignupSession>();
    public DbSet<RecurringBillingAttempt> RecurringBillingAttempts => Set<RecurringBillingAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EntitlementsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
