using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Analytics.Domain.Entities;

namespace Analytics.Infrastructure.Persistence.Configurations;

public class AnalyticsEventConfiguration : IEntityTypeConfiguration<AnalyticsEvent>
{
    public void Configure(EntityTypeBuilder<AnalyticsEvent> builder)
    {
        builder.ToTable("AnalyticsEvents");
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

        // Idempotency lookup index (per tenant + key). NOT a DB unique constraint:
        // a partial/filtered unique index (WHERE IdempotencyKey IS NOT NULL) is the
        // only correct cross-provider form — SQL Server treats multiple NULLs as
        // equal and would reject the many null-key events, while the filter syntax
        // diverges per provider and would fork the shared model snapshot. Idempotency
        // is therefore enforced in AnalyticsRecorder via a key lookup before insert;
        // this index keeps that lookup fast.
        builder.HasIndex(e => new { e.TenantId, e.IdempotencyKey });
    }
}
