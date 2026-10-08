using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Analytics.Domain.Entities;

namespace Analytics.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class AnalyticsEventConfiguration : IEntityTypeConfiguration<AnalyticsEvent>
{
    public void Configure(EntityTypeBuilder<AnalyticsEvent> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.EventName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(e => e.SourceModule)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.SubjectEntityTypeKey)
            .HasMaxLength(100);

        builder.Property(e => e.Unit)
            .HasMaxLength(32);

        builder.Property(e => e.IdempotencyKey)
            .HasMaxLength(200);

        builder.Property(e => e.Value)
            .HasPrecision(18, 4);

        // Primary read path: the event stream filtered by name, most recent first.
        builder.HasIndex(e => new { e.TenantId, e.EventName, e.OccurredAt });

        // Subject lookups (all events about one host entity).
        builder.HasIndex(e => new { e.SubjectEntityTypeKey, e.SubjectEntityId });

        // Idempotency uniqueness (per tenant + key), enforced at the DB level, not just
        // by AnalyticsRecorder's check-then-insert (which is TOCTOU-vulnerable to two
        // truly concurrent RecordAsync calls racing on the same key). Both TenantId and
        // IdempotencyKey are nullable columns, so EF Core automatically generates the
        // correct per-provider filtered form â€” "WHERE [TenantId] IS NOT NULL AND
        // [IdempotencyKey] IS NOT NULL" on SqlServer/Oracle, no filter needed on
        // PostgreSql (NULLs are already distinct there) â€” exactly the same mechanism
        // already relied on for AnalyticsDailyMetricConfiguration's bucket uniqueness.
        // Events recorded without an idempotency key (the common case) are unaffected;
        // a repeated key for the same tenant now fails fast at the DB instead of only
        // racing on the in-app lookup. AnalyticsRecorder.RecordAsync catches the
        // resulting DbUpdateException on the losing insert and treats it as an expected,
        // ignorable duplicate rather than an error.
        builder.HasIndex(e => new { e.TenantId, e.IdempotencyKey })
            .IsUnique();
    }
}
