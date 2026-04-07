using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

// ═══════════════════════════════════════════════════════════════
// Phase 2: Billing & Payments Entity Configurations
// ═══════════════════════════════════════════════════════════════

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.InvoiceNumber).IsRequired().HasMaxLength(50);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(i => i.Source).HasConversion<string>().HasMaxLength(50);
        builder.Property(i => i.Currency).HasConversion<string>().HasMaxLength(10);

        // Amounts
        builder.Property(i => i.Subtotal).HasColumnType("decimal(18,2)");
        builder.Property(i => i.TaxAmount).HasColumnType("decimal(18,2)");
        builder.Property(i => i.DiscountAmount).HasColumnType("decimal(18,2)");
        builder.Property(i => i.TotalAmount).HasColumnType("decimal(18,2)");
        builder.Property(i => i.PlatformFee).HasColumnType("decimal(18,2)");

        // Stripe sync
        builder.Property(i => i.StripeInvoiceId).HasMaxLength(100);
        builder.Property(i => i.StripePaymentIntentId).HasMaxLength(100);
        builder.Property(i => i.StripeHostedUrl).HasMaxLength(2000);
        builder.Property(i => i.StripePdfUrl).HasMaxLength(2000);
        builder.Property(i => i.BrandedPdfPath).HasMaxLength(500);

        // Billing details snapshot
        builder.Property(i => i.CompanyName).HasMaxLength(300);
        builder.Property(i => i.CompanyAddress).HasMaxLength(500);
        builder.Property(i => i.VatId).HasMaxLength(100);
        builder.Property(i => i.TaxRegistrationNumber).HasMaxLength(100);

        // Indexes
        builder.HasIndex(i => i.TenantId);
        builder.HasIndex(i => i.InvoiceNumber).IsUnique();
        builder.HasIndex(i => i.StripeInvoiceId);
        builder.HasIndex(i => i.Status);
        builder.HasIndex(i => new { i.TenantId, i.InvoiceDate });

        // Relationships
        builder
            .HasOne(i => i.Subscription)
            .WithMany()
            .HasForeignKey(i => i.SubscriptionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasMany(i => i.LineItems)
            .WithOne(li => li.Invoice)
            .HasForeignKey(li => li.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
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
        builder.Property(li => li.TotalPrice).HasColumnType("decimal(18,2)");
        builder.Property(li => li.TaxRate).HasColumnType("decimal(5,2)");
        builder.Property(li => li.TaxAmount).HasColumnType("decimal(18,2)");
        builder.Property(li => li.TaxCode).HasMaxLength(50);

        builder.HasIndex(li => li.InvoiceId);
    }
}

public class ProcessedWebhookEventConfiguration : IEntityTypeConfiguration<ProcessedWebhookEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedWebhookEvent> builder)
    {
        builder.ToTable("ProcessedWebhookEvents");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Provider).IsRequired().HasMaxLength(50);
        builder.Property(e => e.EventId).IsRequired().HasMaxLength(200);
        builder.Property(e => e.EventType).IsRequired().HasMaxLength(100);
        builder.Property(e => e.ErrorMessage).HasMaxLength(2000);

        // Unique constraint: one processing per provider event
        builder.HasIndex(e => new { e.Provider, e.EventId }).IsUnique();
        builder.HasIndex(e => e.ProcessedAt);
    }
}

public class UsageRecordConfiguration : IEntityTypeConfiguration<UsageRecord>
{
    public void Configure(EntityTypeBuilder<UsageRecord> builder)
    {
        builder.ToTable("UsageRecords");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.FeatureKey).IsRequired().HasMaxLength(200);

        builder.HasIndex(r => new { r.TenantId, r.FeatureKey, r.PeriodStart });
        builder.HasIndex(r => new { r.TenantId, r.UserId, r.FeatureKey, r.PeriodStart });
        builder.HasIndex(r => r.RecordedAt);
    }
}

// ═══════════════════════════════════════════════════════════════
// Phase 2: Stripe Connect & User Subscriptions
// ═══════════════════════════════════════════════════════════════

public class TenantPaymentConfigurationConfiguration : IEntityTypeConfiguration<TenantPaymentConfiguration>
{
    public void Configure(EntityTypeBuilder<TenantPaymentConfiguration> builder)
    {
        builder.ToTable("TenantPaymentConfigurations");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Mode).HasConversion<string>().HasMaxLength(50);
        builder.Property(c => c.ConnectedAccountStatus).HasConversion<string>().HasMaxLength(50);
        builder.Property(c => c.PayoutSchedule).HasConversion<string>().HasMaxLength(50);
        builder.Property(c => c.StripeConnectedAccountId).HasMaxLength(100);
        builder.Property(c => c.StatementDescriptor).HasMaxLength(22);
        builder.Property(c => c.CommissionPercent).HasColumnType("decimal(5,2)");
        builder.Property(c => c.CommissionFixed).HasColumnType("decimal(18,2)");

        // One config per tenant
        builder.HasIndex(c => c.TenantId).IsUnique();
        builder.HasIndex(c => c.StripeConnectedAccountId);
    }
}

public class ModuleFeatureDefinitionConfiguration : IEntityTypeConfiguration<ModuleFeatureDefinition>
{
    public void Configure(EntityTypeBuilder<ModuleFeatureDefinition> builder)
    {
        builder.ToTable("ModuleFeatureDefinitions");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Key).IsRequired().HasMaxLength(200);
        builder.Property(f => f.Module).IsRequired().HasMaxLength(100);
        builder.Property(f => f.DisplayNameEn).IsRequired().HasMaxLength(300);
        builder.Property(f => f.DisplayNameAr).IsRequired().HasMaxLength(300);
        builder.Property(f => f.DescriptionEn).HasMaxLength(1000);
        builder.Property(f => f.DescriptionAr).HasMaxLength(1000);
        builder.Property(f => f.DefaultValue).IsRequired().HasMaxLength(500);
        builder.Property(f => f.Type).HasConversion<string>().HasMaxLength(50);
        builder.Property(f => f.Unit).HasMaxLength(50);

        builder.HasIndex(f => f.Key).IsUnique();
        builder.HasIndex(f => f.Module);
    }
}

public class TenantPlanConfiguration : IEntityTypeConfiguration<TenantPlan>
{
    public void Configure(EntityTypeBuilder<TenantPlan> builder)
    {
        builder.ToTable("TenantPlans");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Price).HasColumnType("decimal(18,2)");
        builder.Property(p => p.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.BillingCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.PaymentMode).HasConversion<string>().HasMaxLength(50);
        builder.Property(p => p.StripeProductId).HasMaxLength(100);
        builder.Property(p => p.StripePriceId).HasMaxLength(100);

        builder.HasIndex(p => p.TenantId);
        builder.HasIndex(p => new { p.TenantId, p.IsActive });
        builder.HasIndex(p => new { p.TenantId, p.IsDefault });

        builder
            .HasMany(p => p.Features)
            .WithOne(f => f.TenantPlan)
            .HasForeignKey(f => f.TenantPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(p => p.Subscriptions)
            .WithOne(s => s.TenantPlan)
            .HasForeignKey(s => s.TenantPlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class TenantPlanFeatureConfiguration : IEntityTypeConfiguration<TenantPlanFeature>
{
    public void Configure(EntityTypeBuilder<TenantPlanFeature> builder)
    {
        builder.ToTable("TenantPlanFeatures");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.FeatureKey).IsRequired().HasMaxLength(200);
        builder.Property(f => f.Value).IsRequired().HasMaxLength(500);

        // One feature per plan
        builder.HasIndex(f => new { f.TenantPlanId, f.FeatureKey }).IsUnique();
        builder.HasIndex(f => f.TenantPlanId);
    }
}

public class UserSubscriptionConfiguration : IEntityTypeConfiguration<UserSubscription>
{
    public void Configure(EntityTypeBuilder<UserSubscription> builder)
    {
        builder.ToTable("UserSubscriptions");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(s => s.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.Amount).HasColumnType("decimal(18,2)");
        builder.Property(s => s.Source).HasConversion<string>().HasMaxLength(50);
        builder.Property(s => s.StripeCustomerId).HasMaxLength(100);
        builder.Property(s => s.StripeSubscriptionId).HasMaxLength(100);

        builder.HasIndex(s => s.TenantId);
        builder.HasIndex(s => new { s.UserId, s.TenantId });
        builder.HasIndex(s => new { s.TenantId, s.TenantPlanId, s.Status });
        builder.HasIndex(s => s.StripeSubscriptionId);
    }
}

public class UserPlanOverrideConfiguration : IEntityTypeConfiguration<UserPlanOverride>
{
    public void Configure(EntityTypeBuilder<UserPlanOverride> builder)
    {
        builder.ToTable("UserPlanOverrides");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.FeatureKey).IsRequired().HasMaxLength(200);
        builder.Property(o => o.Value).IsRequired().HasMaxLength(500);
        builder.Property(o => o.Reason).HasMaxLength(500);

        // One override per user per feature per tenant
        builder.HasIndex(o => new { o.UserId, o.TenantId, o.FeatureKey }).IsUnique();
        builder.HasIndex(o => new { o.UserId, o.TenantId });
        builder.HasIndex(o => o.ExpiresAt);
    }
}

public class PlatformRevenueRecordConfiguration : IEntityTypeConfiguration<PlatformRevenueRecord>
{
    public void Configure(EntityTypeBuilder<PlatformRevenueRecord> builder)
    {
        builder.ToTable("PlatformRevenueRecords");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.StripeChargeId).IsRequired().HasMaxLength(100);
        builder.Property(r => r.GrossAmount).HasColumnType("decimal(18,2)");
        builder.Property(r => r.PlatformFeeAmount).HasColumnType("decimal(18,2)");
        builder.Property(r => r.NetToTenant).HasColumnType("decimal(18,2)");
        builder.Property(r => r.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(r => r.CommissionPercent).HasColumnType("decimal(5,2)");
        builder.Property(r => r.CommissionFixed).HasColumnType("decimal(18,2)");
        builder.Property(r => r.CommissionSource).HasMaxLength(50);

        builder.HasIndex(r => r.TenantId);
        builder.HasIndex(r => r.StripeChargeId);
        builder.HasIndex(r => r.TransactionDate);
        builder.HasIndex(r => new { r.TenantId, r.TransactionDate });
    }
}
