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
    protected override bool IncludeOutboxInMigrations => true;

    public EntitlementsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Entitlements";

    /// <summary>
    /// Dedicated schema for the Entitlements module (default: "entitlements").
    /// </summary>
    protected override string? Schema => base.Schema ?? "entitlements";

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<Feature> Features => Set<Feature>();
    public DbSet<Edition> Editions => Set<Edition>();
    public DbSet<EditionCategory> EditionCategories => Set<EditionCategory>();
    public DbSet<EditionFeature> EditionFeatures => Set<EditionFeature>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<TenantFeatureOverride> TenantFeatureOverrides => Set<TenantFeatureOverride>();
    public DbSet<TrialSnapshot> TrialSnapshots => Set<TrialSnapshot>();
    public DbSet<QuotaCounter> QuotaCounters => Set<QuotaCounter>();
    public DbSet<QuotaReservationLease> QuotaReservationLeases => Set<QuotaReservationLease>();
    public DbSet<TrialNotification> TrialNotifications => Set<TrialNotification>();
    public DbSet<EditionVersion> EditionVersions => Set<EditionVersion>();
    public DbSet<EditionPrice> EditionPrices => Set<EditionPrice>();
    public DbSet<OverrideCostAdjustment> OverrideCostAdjustments => Set<OverrideCostAdjustment>();
    public DbSet<EditionPromotion> EditionPromotions => Set<EditionPromotion>();
    public DbSet<PromotionRedemption> PromotionRedemptions => Set<PromotionRedemption>();
    public DbSet<OperationalAlert> OperationalAlerts => Set<OperationalAlert>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<DunningNotification> DunningNotifications => Set<DunningNotification>();

    // ── Tier 2: Customer Account Subscription System ──
    public DbSet<TenantPlan> TenantPlans => Set<TenantPlan>();
    public DbSet<TenantPlanFeature> TenantPlanFeatures => Set<TenantPlanFeature>();
    public DbSet<CustomerAccountSubscription> CustomerAccountSubscriptions => Set<CustomerAccountSubscription>();
    public DbSet<TenantFeatureDefinition> TenantFeatureDefinitions =>
        Set<TenantFeatureDefinition>();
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
    public DbSet<AnalyticsReportPreference> AnalyticsReportPreferences =>
        Set<AnalyticsReportPreference>();

    // ── Post-Billing Commission System (PayPal/Paymob Tier 2) ──
    public DbSet<CommissionLedgerEntry> CommissionLedgerEntries => Set<CommissionLedgerEntry>();
    public DbSet<CommissionInvoice> CommissionInvoices => Set<CommissionInvoice>();
    public DbSet<CommissionChargeAttempt> CommissionChargeAttempts =>
        Set<CommissionChargeAttempt>();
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
    public DbSet<RecurringBillingAttempt> RecurringBillingAttempts =>
        Set<RecurringBillingAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EntitlementsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
        ApplyProviderSpecificIndexFilters(modelBuilder);
        ApplyQuotaCounterInvariants(modelBuilder);
    }

    /// <summary>
    /// VEN-01A (D-Q5): a quota counter may never hold negative usage or negative reservations.
    ///
    /// The guarded UPDATEs in <c>QuotaCounterRepository</c> keep this true — each decrement carries
    /// its own <c>&gt; 0</c> predicate — but those are application logic, and the failure mode of a
    /// defect there is both invisible and self-perpetuating: a negative <c>Reserved</c> grants free
    /// quota to that tenant forever, since every subsequent <c>Used + Reserved &lt; Max</c> check
    /// passes. A CHECK constraint is what makes the state unrepresentable rather than merely
    /// unreachable by the current code paths.
    ///
    /// Declared here rather than in <c>QuotaCounterConfiguration</c> because the SQL body is raw and
    /// must name the PHYSICAL column, which differs per provider (see
    /// <c>DatabaseConventions.ConvertColumnName</c>); entity configurations are shared across all
    /// three provider contexts, so a literal there would be correct on at most one. Running after
    /// <c>base.OnModelCreating</c> means the names are already resolved and can be read back from
    /// the model instead of restated. Mirrors the same pattern applied to
    /// <c>ResourceCapacityBucket</c> for VEN-02.
    ///
    /// No upper bound is enforceable here: <c>Max</c> is on this same row but is itself mutable by
    /// provisioning, and a tenant legitimately sits at <c>Used + Reserved == Max</c>.
    /// </summary>
    private void ApplyQuotaCounterInvariants(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<QuotaCounter>();

        // PostgreSQL and Oracle both delimit with double quotes; SQL Server uses brackets.
        string Quote(string column) =>
            Provider == DatabaseProvider.SqlServer ? $"[{column}]" : $"\"{column}\"";

        var used = entity.Metadata.FindProperty(nameof(QuotaCounter.Used))!.GetColumnName();
        var reserved = entity.Metadata.FindProperty(nameof(QuotaCounter.Reserved))!.GetColumnName();

        entity.ToTable(t =>
        {
            t.HasCheckConstraint("CK_QuotaCounters_Used_NonNegative", $"{Quote(used)} >= 0");
            t.HasCheckConstraint(
                "CK_QuotaCounters_Reserved_NonNegative",
                $"{Quote(reserved)} >= 0"
            );
        });
    }

    /// <summary>
    /// Applies the "active"/"not deleted" scoping for two unique indexes whose filter text
    /// cannot be a single provider-agnostic string (see remarks on GatewayPriceMappingConfiguration
    /// and TenantPaymentGatewayConfiguration). Runs after DatabaseConventions has already renamed
    /// columns for the active provider (PascalCase on SqlServer, snake_case on PostgreSql,
    /// UPPERCASE on Oracle — see DatabaseConventions.ApplyConventions, invoked from
    /// BaseDbContext.OnModelCreating before this method runs), so each branch below references
    /// the column name as it actually exists for that provider.
    /// Oracle intentionally gets no filter here: BaseDbContext already avoids IsDeleted-based
    /// global query filters because "the Oracle EF Core provider has issues with boolean
    /// handling in query filters". Separately, and empirically confirmed by generating the
    /// Oracle DDL offline (see reports/SCRIPE_CustomFields_Oracle_HasFilter_Finding.md in the
    /// superproject): Oracle's EF Core provider accepts HasFilter(...) into the model — it is
    /// not rejected — and then silently drops it when generating DDL, neither emitting a WHERE
    /// clause nor raising an error. So even if a filter were supplied here for Oracle, it would
    /// not take effect. The index still exists for Oracle — it just applies to all rows,
    /// including soft-deleted/inactive ones, so reusing a key after delete/deactivation on
    /// Oracle requires clearing out the old row first.
    /// </summary>
    private void ApplyProviderSpecificIndexFilters(ModelBuilder modelBuilder)
    {
        if (Provider == DatabaseProvider.SqlServer)
        {
            modelBuilder
                .Entity<GatewayPriceMapping>()
                .HasIndex(m => new { m.EditionPriceId, m.Gateway })
                .HasFilter("\"IsActive\" = 1");

            modelBuilder
                .Entity<TenantPaymentGateway>()
                .HasIndex(e => new { e.TenantId, e.Gateway })
                .HasFilter("\"IsDeleted\" = 0");
        }
        else if (Provider == DatabaseProvider.PostgreSql)
        {
            modelBuilder
                .Entity<GatewayPriceMapping>()
                .HasIndex(m => new { m.EditionPriceId, m.Gateway })
                .HasFilter("\"is_active\" = true");

            modelBuilder
                .Entity<TenantPaymentGateway>()
                .HasIndex(e => new { e.TenantId, e.Gateway })
                .HasFilter("\"is_deleted\" = false");
        }
        // DatabaseProvider.Oracle: left unfiltered — see remarks above.
    }
}
