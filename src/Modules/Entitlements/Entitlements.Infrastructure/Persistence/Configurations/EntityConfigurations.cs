using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

public class FeatureConfiguration : IEntityTypeConfiguration<Feature>
{
    public void Configure(EntityTypeBuilder<Feature> builder)
    {
        builder.ToTable("Features");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Name).IsRequired().HasMaxLength(200);
        builder.Property(f => f.DisplayNameEn).HasMaxLength(300);
        builder.Property(f => f.DisplayNameAr).HasMaxLength(300);
        builder.Property(f => f.DefaultValue).IsRequired().HasMaxLength(500);
        builder.Property(f => f.Module).IsRequired().HasMaxLength(100);
        builder.Property(f => f.Description).HasMaxLength(500);
        builder.Property(f => f.Category).HasMaxLength(100);
        builder.Property(f => f.ValueType).HasConversion<string>().HasMaxLength(50);

        builder.HasIndex(f => f.Name).IsUnique();
        builder.HasIndex(f => f.Module);
        builder.HasIndex(f => f.IsDeleted);

        builder
            .HasMany(f => f.EditionFeatures)
            .WithOne(ef => ef.Feature)
            .HasForeignKey(ef => ef.FeatureId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class EditionConfiguration : IEntityTypeConfiguration<Edition>
{
    public void Configure(EntityTypeBuilder<Edition> builder)
    {
        builder.ToTable("Editions");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.DisplayNameEn).HasMaxLength(300);
        builder.Property(e => e.DisplayNameAr).HasMaxLength(300);
        builder.Property(e => e.Description).HasMaxLength(1000);
        builder.Property(e => e.Tagline).HasMaxLength(200);
        builder.Property(e => e.RecommendationLabels).HasMaxLength(1000);

        builder.HasIndex(e => e.Name).IsUnique();
        builder.HasIndex(e => e.CreatedByTenantId);
        builder.HasIndex(e => e.IsDeleted);
        builder.HasIndex(e => e.IsRetired);

        builder
            .HasMany(e => e.Features)
            .WithOne(ef => ef.Edition)
            .HasForeignKey(ef => ef.EditionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(e => e.Subscriptions)
            .WithOne(s => s.Edition)
            .HasForeignKey(s => s.EditionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Self-referencing fallback edition (Pro → Free)
        builder
            .HasOne(e => e.FallbackEdition)
            .WithMany()
            .HasForeignKey(e => e.FallbackEditionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Overflow policy for downgrades (stored as string for readability)
        builder
            .Property(e => e.OverflowPolicy)
            .HasConversion<string>()
            .HasMaxLength(50)
            .HasDefaultValue(OverflowPolicy.Block);

        // Prices relationship
        builder
            .HasMany(e => e.Prices)
            .WithOne(p => p.Edition)
            .HasForeignKey(p => p.EditionId)
            .OnDelete(DeleteBehavior.Cascade);

        // MaxActiveSubscriptions: -1 = unlimited, 0 = blocked, N = limit
        builder.Property(e => e.MaxActiveSubscriptions).HasDefaultValue(-1);
    }
}

public class EditionFeatureConfiguration : IEntityTypeConfiguration<EditionFeature>
{
    public void Configure(EntityTypeBuilder<EditionFeature> builder)
    {
        builder.ToTable("EditionFeatures");
        builder.HasKey(ef => ef.Id);

        builder.Property(ef => ef.Value).IsRequired().HasMaxLength(500);

        // One feature value per edition
        builder.HasIndex(ef => new { ef.EditionId, ef.FeatureId }).IsUnique();
        builder.HasIndex(ef => ef.EditionId);
        builder.HasIndex(ef => ef.FeatureId);
        builder.HasIndex(ef => ef.IsDeleted);
    }
}

public class TenantSubscriptionConfiguration : IEntityTypeConfiguration<TenantSubscription>
{
    public void Configure(EntityTypeBuilder<TenantSubscription> builder)
    {
        builder.ToTable("TenantSubscriptions");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Type).HasConversion<string>().HasMaxLength(50);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(50);

        builder.HasIndex(s => s.TenantId);
        builder.HasIndex(s => new
        {
            s.TenantId,
            s.Type,
            s.Status,
        });
        builder.HasIndex(s => s.EditionId);
        builder.HasIndex(s => s.IsDeleted);
        builder.HasIndex(s => s.TrialEndsAt);
        builder.HasIndex(s => s.GracePeriodEndsAt);

        builder.Property(s => s.ExpiryBehavior).HasConversion<string>().HasMaxLength(50);

        // Downgrade tracking
        builder.Property(s => s.DowngradedFromType).HasConversion<string>().HasMaxLength(50);

        builder
            .HasOne(s => s.DowngradedFromEdition)
            .WithMany()
            .HasForeignKey(s => s.DowngradedFromEditionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Pricing fields
        builder.Property(s => s.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.BaseAmount).HasColumnType("decimal(18,2)");
        builder.Property(s => s.AdjustmentAmount).HasColumnType("decimal(18,2)");
        builder.Property(s => s.TotalAmount).HasColumnType("decimal(18,2)");
        builder.Property(s => s.TotalAmountUsd).HasColumnType("decimal(18,2)");
        builder.Property(s => s.ExchangeRateToUsd).HasColumnType("decimal(18,6)");

        // Promotion tracking
        builder.Property(s => s.AppliedPromoCode).HasMaxLength(50);
        builder.Property(s => s.AppliedPromotionName).HasMaxLength(200);
        builder.Property(s => s.PromotionDiscount).HasColumnType("decimal(18,2)");

        // Payment gateway integration
        builder.Property(s => s.GatewayCustomerId).HasMaxLength(255);
        builder.Property(s => s.GatewaySubscriptionId).HasMaxLength(255);
        builder.HasIndex(s => s.GatewaySubscriptionId);

        // Refund tracking
        builder.Property(s => s.RefundType).HasConversion<string>().HasMaxLength(50);
        builder.Property(s => s.RefundAmount).HasColumnType("decimal(18,2)");
        builder.Property(s => s.RefundReason).HasMaxLength(500);
        builder.Property(s => s.SuspensionReason).HasMaxLength(500);
    }
}

public class TenantFeatureOverrideConfiguration : IEntityTypeConfiguration<TenantFeatureOverride>
{
    public void Configure(EntityTypeBuilder<TenantFeatureOverride> builder)
    {
        builder.ToTable("TenantFeatureOverrides");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Value).IsRequired().HasMaxLength(500);
        builder.Property(o => o.Reason).HasMaxLength(500);

        // One override per tenant per feature
        // Note: Global query filter on AuditableEntity already excludes soft-deleted rows from queries.
        // The unique index allows duplicates among soft-deleted rows (acceptable for this use case).
        builder.HasIndex(o => new { o.TenantId, o.FeatureId })
               .IsUnique();
        builder.HasIndex(o => o.TenantId);
        builder.HasIndex(o => o.FeatureId);
        builder.HasIndex(o => o.IsDeleted);

        builder
            .HasOne(o => o.Feature)
            .WithMany()
            .HasForeignKey(o => o.FeatureId)
            .OnDelete(DeleteBehavior.Cascade);

        // 1:1 optional cost adjustment
        builder
            .HasOne(o => o.CostAdjustment)
            .WithOne(c => c.Override)
            .HasForeignKey<OverrideCostAdjustment>(c => c.OverrideId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class QuotaCounterConfiguration : IEntityTypeConfiguration<QuotaCounter>
{
    public void Configure(EntityTypeBuilder<QuotaCounter> builder)
    {
        builder.ToTable("QuotaCounters");
        builder.HasKey(q => q.Id);

        builder.Property(q => q.ResourceType).IsRequired().HasMaxLength(50);

        // One counter per tenant per resource type
        builder.HasIndex(q => new { q.TenantId, q.ResourceType }).IsUnique();
        builder.HasIndex(q => q.TenantId);
        builder.HasIndex(q => q.PoolRootTenantId);
        builder.HasIndex(q => q.IsDeleted);

        // Composite index for pool aggregation queries
        builder.HasIndex(q => new
        {
            q.PoolRootTenantId,
            q.ResourceType,
            q.IsDeleted,
        });
    }
}

public class TrialNotificationConfiguration : IEntityTypeConfiguration<TrialNotification>
{
    public void Configure(EntityTypeBuilder<TrialNotification> builder)
    {
        builder.ToTable("TrialNotifications");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Stage).IsRequired().HasMaxLength(50);
        builder.Property(n => n.SentToEmail).HasMaxLength(256);

        // One notification per subscription per stage
        builder.HasIndex(n => new { n.SubscriptionId, n.Stage }).IsUnique();
        builder.HasIndex(n => n.TenantId);
        builder.HasIndex(n => n.IsDeleted);
    }
}

public class EditionVersionConfiguration : IEntityTypeConfiguration<EditionVersion>
{
    public void Configure(EntityTypeBuilder<EditionVersion> builder)
    {
        builder.ToTable("EditionVersions");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.VersionNumber).IsRequired();
        builder.Property(v => v.ChangeNotes).HasMaxLength(2000);
        builder.Property(v => v.RolloutStrategy).HasConversion<string>().HasMaxLength(50);
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(v => v.FeatureValuesJson).IsRequired();
        builder.Property(v => v.PricingSnapshotJson).HasMaxLength(8000);

        // Indexes
        builder.HasIndex(v => new { v.EditionId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => v.Status);
        builder.HasIndex(v => v.IsDeleted);

        // Navigation
        builder
            .HasOne(v => v.Edition)
            .WithMany(e => e.Versions)
            .HasForeignKey(v => v.EditionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class EditionPriceConfiguration : IEntityTypeConfiguration<EditionPrice>
{
    public void Configure(EntityTypeBuilder<EditionPrice> builder)
    {
        builder.ToTable("EditionPrices");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.BillingCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Amount).HasColumnType("decimal(18,2)");

        // Composite unique: one price per edition per currency per billing cycle
        builder
            .HasIndex(p => new
            {
                p.EditionId,
                p.Currency,
                p.BillingCycle,
            })
            .IsUnique();
        builder.HasIndex(p => p.EditionId);
        builder.HasIndex(p => p.IsDeleted);
    }
}

public class OverrideCostAdjustmentConfiguration : IEntityTypeConfiguration<OverrideCostAdjustment>
{
    public void Configure(EntityTypeBuilder<OverrideCostAdjustment> builder)
    {
        builder.ToTable("OverrideCostAdjustments");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.AmountUsd).HasColumnType("decimal(18,2)");
        builder.Property(a => a.Reason).HasMaxLength(500);

        // 1:1 with TenantFeatureOverride
        // Note: Global query filter handles soft-delete exclusion from queries.
        builder.HasIndex(a => a.OverrideId)
               .IsUnique();
        builder.HasIndex(a => a.IsDeleted);
    }
}

public class EditionPromotionConfiguration : IEntityTypeConfiguration<EditionPromotion>
{
    public void Configure(EntityTypeBuilder<EditionPromotion> builder)
    {
        builder.ToTable("EditionPromotions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.DiscountValue).HasColumnType("decimal(18,2)");
        builder.Property(p => p.DiscountCurrency).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.ApplicableCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.PromoCode).HasMaxLength(50);

        // FK: Edition → Promotions
        builder
            .HasOne(p => p.Edition)
            .WithMany(e => e.Promotions)
            .HasForeignKey(p => p.EditionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes
        builder.HasIndex(p => p.EditionId);
        builder.HasIndex(p => p.IsActive);
        builder.HasIndex(p => p.IsDeleted);

        // Unique promo code per edition.
        // Note: No HasFilter — filtered indexes use provider-specific syntax
        // (SQL Server: [Column], PostgreSQL: "Column", Oracle: no support).
        // NULL values are inherently distinct in unique indexes across all 3 providers,
        // so NULL PromoCode rows won't cause constraint violations.
        builder
            .HasIndex(p => new { p.EditionId, p.PromoCode })
            .IsUnique();
    }
}

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.InvoiceNumber).IsRequired().HasMaxLength(50);
        builder.Property(i => i.SequenceNumber).ValueGeneratedOnAdd();  // DB auto-increment
        builder.Property(i => i.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(i => i.SubTotal).HasColumnType("decimal(18,2)");
        builder.Property(i => i.DiscountAmount).HasColumnType("decimal(18,2)");
        builder.Property(i => i.TaxAmount).HasColumnType("decimal(18,2)");
        builder.Property(i => i.Total).HasColumnType("decimal(18,2)");
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(i => i.BillingCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.StripeInvoiceId).HasMaxLength(255);
        builder.Property(i => i.StripePaymentIntentId).HasMaxLength(255);
        builder.Property(i => i.PdfUrl).HasMaxLength(500);
        builder.Property(i => i.Notes).HasMaxLength(1000);

        // Indexes
        builder.HasIndex(i => i.TenantId);
        builder.HasIndex(i => i.SubscriptionId);
        builder.HasIndex(i => i.InvoiceNumber).IsUnique();
        builder.HasIndex(i => i.StripeInvoiceId);
        builder.HasIndex(i => i.Status);
        builder.HasIndex(i => i.IsDeleted);

        // FK: Invoice → Subscription (optional, Restrict to avoid cascade chain)
        builder
            .HasOne(i => i.Subscription)
            .WithMany()
            .HasForeignKey(i => i.SubscriptionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // Children
        builder
            .HasMany(i => i.LineItems)
            .WithOne(li => li.Invoice)
            .HasForeignKey(li => li.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(i => i.Transactions)
            .WithOne(t => t.Invoice!)
            .HasForeignKey(t => t.InvoiceId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class InvoiceLineItemConfiguration : IEntityTypeConfiguration<InvoiceLineItem>
{
    public void Configure(EntityTypeBuilder<InvoiceLineItem> builder)
    {
        builder.ToTable("InvoiceLineItems");
        builder.HasKey(li => li.Id);

        builder.Property(li => li.Description).IsRequired().HasMaxLength(500);
        builder.Property(li => li.UnitPrice).HasColumnType("decimal(18,2)");
        builder.Property(li => li.Total).HasColumnType("decimal(18,2)");

        // Indexes
        builder.HasIndex(li => li.InvoiceId);
        builder.HasIndex(li => li.IsDeleted);
    }
}

public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Gateway).HasConversion<string>().HasMaxLength(50);
        builder.Property(t => t.GatewayTransactionId).HasMaxLength(255);
        builder.Property(t => t.GatewayCustomerId).HasMaxLength(255);
        builder.Property(t => t.Amount).HasColumnType("decimal(18,2)");
        builder.Property(t => t.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(t => t.FailureReason).HasMaxLength(1000);
        builder.Property(t => t.GatewayResponse).HasMaxLength(4000);

        // InvoiceId is OPTIONAL — standalone events (payment_intent.succeeded,
        // charge.refunded) create audit transactions before an Invoice exists.
        builder.Property(t => t.InvoiceId).IsRequired(false);

        // Indexes
        builder.HasIndex(t => t.InvoiceId);
        builder.HasIndex(t => t.TenantId);
        builder.HasIndex(t => t.GatewayTransactionId);
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.IsDeleted);
    }
}

// ──────────────────────────────────────────────────────────────────
// TIER 2: USER SUBSCRIPTION SYSTEM (Elevated to Edition Parity)
// ──────────────────────────────────────────────────────────────────

public class TenantFeatureDefinitionConfiguration : IEntityTypeConfiguration<Entitlements.Domain.Entities.TenantFeatureDefinition>
{
    public void Configure(EntityTypeBuilder<Entitlements.Domain.Entities.TenantFeatureDefinition> builder)
    {
        builder.ToTable("TenantFeatureDefinitions");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Key).IsRequired().HasMaxLength(200);
        builder.Property(f => f.DisplayNameEn).HasMaxLength(300);
        builder.Property(f => f.DisplayNameAr).HasMaxLength(300);
        builder.Property(f => f.DefaultValue).IsRequired().HasMaxLength(500);
        builder.Property(f => f.Category).HasMaxLength(100);
        builder.Property(f => f.Description).HasMaxLength(500);
        builder.Property(f => f.ValueType).HasConversion<string>().HasMaxLength(50);

        // Unique key per tenant
        builder.HasIndex(f => new { f.TenantId, f.Key }).IsUnique();
        builder.HasIndex(f => f.TenantId);
        builder.HasIndex(f => f.IsDeleted);

        builder
            .HasMany(f => f.PlanFeatures)
            .WithOne(pf => pf.TenantFeatureDefinition)
            .HasForeignKey(pf => pf.TenantFeatureDefinitionId)
            .OnDelete(DeleteBehavior.Restrict); // Block cascade — require explicit removal from plans
    }
}

public class TenantPlanConfiguration : IEntityTypeConfiguration<Entitlements.Domain.Entities.TenantPlan>
{
    public void Configure(EntityTypeBuilder<Entitlements.Domain.Entities.TenantPlan> builder)
    {
        builder.ToTable("TenantPlans");
        builder.HasKey(p => p.Id);

        // ── Identity ──
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.DisplayNameEn).HasMaxLength(300);
        builder.Property(p => p.DisplayNameAr).HasMaxLength(300);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Tagline).HasMaxLength(200);

        // ── Lifecycle ──
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);

        // ── Visual ──
        builder.Property(p => p.BadgeText).HasMaxLength(50);
        builder.Property(p => p.Color).HasMaxLength(20);
        builder.Property(p => p.IconName).HasMaxLength(50);

        // ── Indexes ──
        builder.HasIndex(p => new { p.TenantId, p.Name }).IsUnique();
        builder.HasIndex(p => p.TenantId);
        builder.HasIndex(p => p.IsActive);
        builder.HasIndex(p => p.IsPublic);
        builder.HasIndex(p => p.Status);
        builder.HasIndex(p => p.IsDeleted);
        builder.HasIndex(p => new { p.TenantId, p.SortOrder });

        // ── Relationships ──
        builder
            .HasMany(p => p.Features)
            .WithOne(f => f.TenantPlan)
            .HasForeignKey(f => f.TenantPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(p => p.Prices)
            .WithOne(pr => pr.TenantPlan)
            .HasForeignKey(pr => pr.TenantPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(p => p.Versions)
            .WithOne(v => v.TenantPlan)
            .HasForeignKey(v => v.TenantPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(p => p.Promotions)
            .WithOne(pr => pr.TenantPlan)
            .HasForeignKey(pr => pr.TenantPlanId)
            .IsRequired(false) // Null = promotion applies to all plans
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasMany(p => p.Subscriptions)
            .WithOne(s => s.TenantPlan)
            .HasForeignKey(s => s.TenantPlanId)
            .OnDelete(DeleteBehavior.Restrict);

        // Self-referencing fallback plan
        builder
            .HasOne(p => p.FallbackPlan)
            .WithMany()
            .HasForeignKey(p => p.FallbackPlanId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class TenantPlanFeatureConfiguration : IEntityTypeConfiguration<Entitlements.Domain.Entities.TenantPlanFeature>
{
    public void Configure(EntityTypeBuilder<Entitlements.Domain.Entities.TenantPlanFeature> builder)
    {
        builder.ToTable("TenantPlanFeatures");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Value).IsRequired().HasMaxLength(500);

        // Composite unique: one value per feature definition per plan
        builder.HasIndex(f => new { f.TenantPlanId, f.TenantFeatureDefinitionId }).IsUnique();
        builder.HasIndex(f => f.TenantPlanId);
        builder.HasIndex(f => f.TenantFeatureDefinitionId);
    }
}

public class TenantPlanPriceConfiguration : IEntityTypeConfiguration<Entitlements.Domain.Entities.TenantPlanPrice>
{
    public void Configure(EntityTypeBuilder<Entitlements.Domain.Entities.TenantPlanPrice> builder)
    {
        builder.ToTable("TenantPlanPrices");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Currency).IsRequired().HasMaxLength(10);
        builder.Property(p => p.BillingCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Amount).HasColumnType("decimal(18,2)");

        // Composite unique: one price per currency per cycle per plan
        builder.HasIndex(p => new { p.TenantPlanId, p.Currency, p.BillingCycle }).IsUnique();
        builder.HasIndex(p => p.TenantPlanId);
    }
}

public class TenantPlanVersionConfiguration : IEntityTypeConfiguration<Entitlements.Domain.Entities.TenantPlanVersion>
{
    public void Configure(EntityTypeBuilder<Entitlements.Domain.Entities.TenantPlanVersion> builder)
    {
        builder.ToTable("TenantPlanVersions");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.ChangeNotes).HasMaxLength(2000);
        builder.Property(v => v.FeatureValuesJson).IsRequired();
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);

        // Composite unique: one version number per plan
        builder.HasIndex(v => new { v.TenantPlanId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => v.TenantPlanId);
        builder.HasIndex(v => v.Status);
        builder.HasIndex(v => v.IsDeleted);
    }
}

public class TenantPlanPromotionConfiguration : IEntityTypeConfiguration<Entitlements.Domain.Entities.TenantPlanPromotion>
{
    public void Configure(EntityTypeBuilder<Entitlements.Domain.Entities.TenantPlanPromotion> builder)
    {
        builder.ToTable("TenantPlanPromotions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.DiscountType).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.DiscountValue).HasColumnType("decimal(18,2)");
        builder.Property(p => p.MinimumAmount).HasColumnType("decimal(18,2)");
        builder.Property(p => p.ApplicableCycles).HasMaxLength(100);

        // Unique promo code per tenant
        builder.HasIndex(p => new { p.TenantId, p.Code }).IsUnique();
        builder.HasIndex(p => p.TenantId);
        builder.HasIndex(p => p.TenantPlanId);
        builder.HasIndex(p => p.IsDeleted);
    }
}

public class UserSubscriptionConfiguration : IEntityTypeConfiguration<Entitlements.Domain.Entities.UserSubscription>
{
    public void Configure(EntityTypeBuilder<Entitlements.Domain.Entities.UserSubscription> builder)
    {
        builder.ToTable("UserSubscriptions");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.ExternalRef).HasMaxLength(255);
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.Property(s => s.PromotionCode).HasMaxLength(50);
        builder.Property(s => s.DiscountAmount).HasColumnType("decimal(18,2)");
        builder.Property(s => s.OriginalPrice).HasColumnType("decimal(18,2)");
        builder.Property(s => s.PaymentMethod).HasMaxLength(50);
        builder.Property(s => s.ExternalPaymentId).HasMaxLength(255);

        // Indexes
        builder.HasIndex(s => new { s.UserId, s.TenantId, s.Status });
        builder.HasIndex(s => s.TenantId);
        builder.HasIndex(s => s.UserId);
        builder.HasIndex(s => s.TenantPlanId);
        builder.HasIndex(s => s.Status);
        builder.HasIndex(s => s.ExpiresAt);
        builder.HasIndex(s => s.TrialEndsAt);
        builder.HasIndex(s => s.IsDeleted);

        // Promotion relationship (nullable — promotion may be deleted)
        builder
            .HasOne(s => s.Promotion)
            .WithMany()
            .HasForeignKey(s => s.PromotionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Ignore computed properties (not persisted)
        builder.Ignore(s => s.IsActive);
        builder.Ignore(s => s.IsExpiringSoon);
        builder.Ignore(s => s.DaysRemaining);
    }
}

// ═══════════════════════════════════════════════════════════
// Stripe Connect
// ═══════════════════════════════════════════════════════════

public class ConnectPlatformSettingsConfiguration : IEntityTypeConfiguration<ConnectPlatformSettings>
{
    public void Configure(EntityTypeBuilder<ConnectPlatformSettings> builder)
    {
        builder.ToTable("ConnectPlatformSettings");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.GlobalCommissionRate).HasColumnType("decimal(5,4)");

        // No complex indexes needed — singleton access is always by PK
        builder.HasIndex(s => s.IsDeleted);

        // NOTE: Initial seed is handled by EntitlementsStartupSeeder, not HasData.
        // Using HasData for singletons can cause cross-entity ID conflicts in EF.
    }
}

public class TenantStripeAccountConfiguration : IEntityTypeConfiguration<TenantStripeAccount>
{
    public void Configure(EntityTypeBuilder<TenantStripeAccount> builder)
    {
        builder.ToTable("TenantStripeAccounts");
        builder.HasKey(a => a.Id);

        // Core identity
        builder.Property(a => a.StripeAccountId).HasMaxLength(255).IsRequired();
        builder.Property(a => a.AccountType).HasConversion<string>().HasMaxLength(20);

        // Onboarding
        builder.Property(a => a.OnboardingStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.DisabledReason).HasMaxLength(1000);

        // Configuration
        builder.Property(a => a.DefaultCurrency).HasMaxLength(3);
        builder.Property(a => a.Country).HasMaxLength(2);
        builder.Property(a => a.CommissionRate).HasColumnType("decimal(5,4)");

        // Tracking
        builder.Property(a => a.TotalPayoutsAmount).HasColumnType("decimal(18,2)");

        // Unique constraints
        builder.HasIndex(a => a.TenantId).IsUnique();
        builder.HasIndex(a => a.StripeAccountId).IsUnique();

        // Indexes
        builder.HasIndex(a => a.OnboardingStatus);
        builder.HasIndex(a => a.IsDeleted);

        // Ignore computed
        builder.Ignore(a => a.IsFullyOnboarded);
    }
}

public class PlatformCommissionConfiguration : IEntityTypeConfiguration<PlatformCommission>
{
    public void Configure(EntityTypeBuilder<PlatformCommission> builder)
    {
        builder.ToTable("PlatformCommissions");
        builder.HasKey(c => c.Id);

        // Stripe IDs
        builder.Property(c => c.StripePaymentIntentId).HasMaxLength(255).IsRequired();
        builder.Property(c => c.StripeTransferId).HasMaxLength(255);
        builder.Property(c => c.StripeChargeId).HasMaxLength(255);

        // Financials
        builder.Property(c => c.GrossAmount).HasColumnType("decimal(18,2)");
        builder.Property(c => c.CommissionAmount).HasColumnType("decimal(18,2)");
        builder.Property(c => c.CommissionRate).HasColumnType("decimal(5,4)");
        builder.Property(c => c.NetAmount).HasColumnType("decimal(18,2)");
        builder.Property(c => c.Currency).HasMaxLength(3).IsRequired();
        builder.Property(c => c.RefundedAmount).HasColumnType("decimal(18,2)");

        // Status
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(30);

        // Indexes
        builder.HasIndex(c => c.TenantId);
        builder.HasIndex(c => c.UserSubscriptionId);
        builder.HasIndex(c => c.StripePaymentIntentId).IsUnique();
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.IsDeleted);
        builder.HasIndex(c => new { c.TenantId, c.CreatedAt }); // Commission dashboard queries

        // Relationships
        builder
            .HasOne(c => c.UserSubscription)
            .WithMany()
            .HasForeignKey(c => c.UserSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(c => c.TenantStripeAccount)
            .WithMany()
            .HasForeignKey(c => c.TenantStripeAccountId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

// ── Revenue Analytics ────────────────────────────────────────────

public class AnalyticsSnapshotConfiguration : IEntityTypeConfiguration<AnalyticsSnapshot>
{
    public void Configure(EntityTypeBuilder<AnalyticsSnapshot> builder)
    {
        builder.ToTable("AnalyticsSnapshots");
        builder.HasKey(s => s.Id);

        // Composite unique index: one snapshot per tenant per month
        builder.HasIndex(s => new { s.TenantId, s.Month }).IsUnique();

        // Query indexes
        builder.HasIndex(s => s.TenantId);
        builder.HasIndex(s => s.Month);
        builder.HasIndex(s => s.HealthScore);
        builder.HasIndex(s => s.IsDeleted);

        // Currency
        builder.Property(s => s.Currency).HasMaxLength(3).IsRequired();

        // All decimal properties already have [Column(TypeName)] annotations
        // but explicit Precision calls ensure provider-agnostic behavior
        builder.Property(s => s.MrrStart).HasPrecision(18, 2);
        builder.Property(s => s.MrrEnd).HasPrecision(18, 2);
        builder.Property(s => s.MrrNew).HasPrecision(18, 2);
        builder.Property(s => s.MrrExpansion).HasPrecision(18, 2);
        builder.Property(s => s.MrrContraction).HasPrecision(18, 2);
        builder.Property(s => s.MrrChurn).HasPrecision(18, 2);
        builder.Property(s => s.MrrReactivation).HasPrecision(18, 2);
        builder.Property(s => s.TotalRevenue).HasPrecision(18, 2);
        builder.Property(s => s.Arpu).HasPrecision(18, 2);
        builder.Property(s => s.HealthScore).HasPrecision(5, 2);
        builder.Property(s => s.PreviousHealthScore).HasPrecision(5, 2);
    }
}

public class AnalyticsReportPreferenceConfiguration : IEntityTypeConfiguration<AnalyticsReportPreference>
{
    public void Configure(EntityTypeBuilder<AnalyticsReportPreference> builder)
    {
        builder.ToTable("AnalyticsReportPreferences");
        builder.HasKey(p => p.Id);

        // One preference per admin
        builder.HasIndex(p => p.AdminId).IsUnique();
        builder.HasIndex(p => p.Cadence);
        builder.HasIndex(p => p.IsDeleted);

        builder.Property(p => p.Email).HasMaxLength(256);
        builder.Property(p => p.Currency).HasMaxLength(3).IsRequired();
        builder.Property(p => p.Cadence).HasConversion<string>().HasMaxLength(20);
    }
}
