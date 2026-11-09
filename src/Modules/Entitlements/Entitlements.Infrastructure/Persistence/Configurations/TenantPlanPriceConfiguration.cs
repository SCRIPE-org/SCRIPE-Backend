using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantPlanPrice records.
/// </summary>
public class TenantPlanPriceConfiguration : IEntityTypeConfiguration<TenantPlanPrice>
{
    public void Configure(EntityTypeBuilder<TenantPlanPrice> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Currency).IsRequired().HasMaxLength(10);
        builder.Property(p => p.BillingCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Amount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");

        // Composite unique: one price per currency per cycle per plan
        builder
            .HasIndex(p => new
            {
                p.TenantPlanId,
                p.Currency,
                p.BillingCycle,
            })
            .IsUnique();
        builder.HasIndex(p => p.TenantPlanId);
    }
}
