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

    // ── Phase 2: Billing & Payments ──
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<ProcessedWebhookEvent> ProcessedWebhookEvents => Set<ProcessedWebhookEvent>();
    public DbSet<UsageRecord> UsageRecords => Set<UsageRecord>();

    // ── Phase 2: Stripe Connect & User Subscriptions ──
    public DbSet<TenantPaymentConfiguration> TenantPaymentConfigurations => Set<TenantPaymentConfiguration>();
    public DbSet<ModuleFeatureDefinition> ModuleFeatureDefinitions => Set<ModuleFeatureDefinition>();
    public DbSet<TenantPlan> TenantPlans => Set<TenantPlan>();
    public DbSet<TenantPlanFeature> TenantPlanFeatures => Set<TenantPlanFeature>();
    public DbSet<UserSubscription> UserSubscriptions => Set<UserSubscription>();
    public DbSet<UserPlanOverride> UserPlanOverrides => Set<UserPlanOverride>();
    public DbSet<PlatformRevenueRecord> PlatformRevenueRecords => Set<PlatformRevenueRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EntitlementsDbContext).Assembly);
    }
}
