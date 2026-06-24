
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantPlan records.
/// </summary>
public class TenantPlanConfiguration : IEntityTypeConfiguration<TenantPlan>
{
    public void Configure(EntityTypeBuilder<TenantPlan> builder)
    {
        builder.ToTable("TenantPlans");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.DisplayNameEn).HasMaxLength(300);
        builder.Property(p => p.DisplayNameAr).HasMaxLength(300);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Tagline).HasMaxLength(200);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.BadgeText).HasMaxLength(50);
        builder.Property(p => p.Color).HasMaxLength(20);
        builder.Property(p => p.IconName).HasMaxLength(50);

        builder.HasIndex(p => new { p.TenantId, p.Name }).IsUnique();
        builder.HasIndex(p => p.TenantId);
        builder.HasIndex(p => p.IsActive);
        builder.HasIndex(p => p.IsPublic);
        builder.HasIndex(p => p.Status);
        builder.HasIndex(p => p.IsDeleted);
        builder.HasIndex(p => new { p.TenantId, p.SortOrder });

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