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

        builder
            .HasMany(e => e.Bundles)
            .WithOne(eb => eb.Edition)
            .HasForeignKey(eb => eb.EditionId)
            .OnDelete(DeleteBehavior.Cascade);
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
        builder.HasIndex(o => new { o.TenantId, o.FeatureId }).IsUnique();
        builder.HasIndex(o => o.TenantId);
        builder.HasIndex(o => o.FeatureId);
        builder.HasIndex(o => o.IsDeleted);

        builder
            .HasOne(o => o.Feature)
            .WithMany()
            .HasForeignKey(o => o.FeatureId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class BundleConfiguration : IEntityTypeConfiguration<Bundle>
{
    public void Configure(EntityTypeBuilder<Bundle> builder)
    {
        builder.ToTable("Bundles");
        builder.HasKey(b => b.Id);

        builder.Property(b => b.Name).IsRequired().HasMaxLength(200);
        builder.Property(b => b.DisplayNameEn).HasMaxLength(300);
        builder.Property(b => b.DisplayNameAr).HasMaxLength(300);
        builder.Property(b => b.Description).HasMaxLength(1000);
        builder.Property(b => b.Scope).IsRequired().HasMaxLength(50);

        builder.HasIndex(b => b.Name).IsUnique();
        builder.HasIndex(b => b.CreatedByTenantId);
        builder.HasIndex(b => b.Scope);
        builder.HasIndex(b => b.IsDeleted);
        builder.HasIndex(b => b.IsRetired);

        builder
            .HasMany(b => b.PermissionRules)
            .WithOne(r => r.Bundle)
            .HasForeignKey(r => r.BundleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(b => b.FeatureRules)
            .WithOne(r => r.Bundle)
            .HasForeignKey(r => r.BundleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(b => b.EditionBundles)
            .WithOne(eb => eb.Bundle)
            .HasForeignKey(eb => eb.BundleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class BundlePermissionRuleConfiguration : IEntityTypeConfiguration<BundlePermissionRule>
{
    public void Configure(EntityTypeBuilder<BundlePermissionRule> builder)
    {
        builder.ToTable("BundlePermissionRules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.PermissionCode).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Mode).IsRequired().HasMaxLength(10);

        // One rule per bundle per permission code
        builder.HasIndex(r => new { r.BundleId, r.PermissionCode }).IsUnique();
        builder.HasIndex(r => r.BundleId);
        builder.HasIndex(r => r.IsDeleted);
    }
}

public class BundleFeatureRuleConfiguration : IEntityTypeConfiguration<BundleFeatureRule>
{
    public void Configure(EntityTypeBuilder<BundleFeatureRule> builder)
    {
        builder.ToTable("BundleFeatureRules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.FeatureName).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Value).IsRequired().HasMaxLength(500);

        // One feature rule per bundle per feature name
        builder.HasIndex(r => new { r.BundleId, r.FeatureName }).IsUnique();
        builder.HasIndex(r => r.BundleId);
        builder.HasIndex(r => r.IsDeleted);
    }
}

public class EditionBundleConfiguration : IEntityTypeConfiguration<EditionBundle>
{
    public void Configure(EntityTypeBuilder<EditionBundle> builder)
    {
        builder.ToTable("EditionBundles");
        builder.HasKey(eb => eb.Id);

        // One bundle per edition (no duplicates)
        builder.HasIndex(eb => new { eb.EditionId, eb.BundleId }).IsUnique();
        builder.HasIndex(eb => eb.EditionId);
        builder.HasIndex(eb => eb.BundleId);
        builder.HasIndex(eb => eb.IsDeleted);
    }
}
