using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Analytics.Domain.Entities;

namespace Analytics.Infrastructure.Persistence.Configurations;

public class AnalyticsDailyMetricConfiguration : IEntityTypeConfiguration<AnalyticsDailyMetric>
{
    public void Configure(EntityTypeBuilder<AnalyticsDailyMetric> builder)
    {
        builder.ToTable("AnalyticsDailyMetrics");
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.EventName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(e => e.ValueSum).HasPrecision(18, 4);
        builder.Property(e => e.ValueMin).HasPrecision(18, 4);
        builder.Property(e => e.ValueMax).HasPrecision(18, 4);

        // One bucket per (tenant, event name, UTC day). Unique so the recorder's
        // read-or-create fold is race-safe and reads by day are a single seek.
        // All three columns are non-null, so this unique index is valid on every
        // provider (no NULL-equality pitfall).
        builder.HasIndex(e => new { e.TenantId, e.EventName, e.BucketDateUtc })
            .IsUnique();
    }
}
