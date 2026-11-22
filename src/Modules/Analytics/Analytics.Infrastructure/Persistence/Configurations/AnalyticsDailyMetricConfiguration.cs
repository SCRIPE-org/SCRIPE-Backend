using Analytics.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Analytics.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class AnalyticsDailyMetricConfiguration : IEntityTypeConfiguration<AnalyticsDailyMetric>
{
    public void Configure(EntityTypeBuilder<AnalyticsDailyMetric> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.EventName).IsRequired().HasMaxLength(150);

        builder.Property(e => e.ValueSum).HasPrecision(18, 4);
        builder.Property(e => e.ValueMin).HasPrecision(18, 4);
        builder.Property(e => e.ValueMax).HasPrecision(18, 4);

        // One bucket per (tenant, event name, UTC day). Unique so the recorder's
        // read-or-create fold is race-safe and reads by day are a single seek.
        // EventName/BucketDateUtc are non-null, but TenantId IS nullable at the schema
        // level (Guid? in C#, `nullable: true` in every provider's migration) — EF Core
        // therefore generates a filtered index on SqlServer/Oracle ("WHERE [TenantId] IS
        // NOT NULL"; no filter needed on PostgreSql, where NULLs are already distinct).
        // That filter is never actually exercised in practice: AnalyticsRecorder (the
        // sole writer) fails closed on a missing tenant, so TenantId is never null on a
        // real row — but the column itself is not schema-non-nullable, so the filter is
        // still the correct, honest reflection of the model, not a no-op safety net.
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.EventName,
                e.BucketDateUtc,
            })
            .IsUnique();
    }
}
