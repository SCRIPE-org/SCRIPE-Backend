
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for AnalyticsSnapshot records.
/// </summary>
public class AnalyticsSnapshotConfiguration : IEntityTypeConfiguration<AnalyticsSnapshot>
{
    public void Configure(EntityTypeBuilder<AnalyticsSnapshot> builder)
    {
        builder.ToTable("AnalyticsSnapshots");
        builder.HasKey(s => s.Id);

        // Composite unique index: one snapshot per tenant per month
        builder.HasIndex(s => new { s.TenantId, s.Month }).IsUnique();
        builder.HasIndex(s => s.TenantId);
        builder.HasIndex(s => s.Month);
        builder.HasIndex(s => s.HealthScore);
        builder.HasIndex(s => s.IsDeleted);

        builder.Property(s => s.Currency).HasMaxLength(3).IsRequired();

        // Explicit Precision calls ensure provider-agnostic behavior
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