using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class CustomFieldValueConfiguration : IEntityTypeConfiguration<CustomFieldValue>
{
    public void Configure(EntityTypeBuilder<CustomFieldValue> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.EntityTypeKey).IsRequired().HasMaxLength(100);

        // Matches CustomField.Options's width -- already proven on all three
        // providers by an existing shipped migration.
        builder.Property(e => e.ValueText).HasMaxLength(4000);

        // Explicit precision: SqlServer/PostgreSql/Oracle default differently.
        builder.Property(e => e.ValueNumber).HasPrecision(18, 6);

        // Wave 3.1 Task 3 (ruling R7): same width as EntityFieldValueConfiguration's
        // ValueTimeZoneId -- both tables get it, because the read cutover is off in every
        // environment, so this table remains the live read source everywhere.
        builder.Property(e => e.ValueTimeZoneId).HasMaxLength(100);

        // Wave 3.1 Task 3 (ruling R8): deliberately NO HasMaxLength -- see
        // EntityFieldValueConfiguration's identical comment on why.
        builder.Property(e => e.ValueLongText);

        // Wave 3.3 Backend Task A (ruling R2): same width as
        // EntityFieldValueConfiguration's ValueCurrencyCode -- both tables get it, because the
        // read cutover is off in every environment, so this table remains the live read source
        // everywhere. ISO 4217 alpha-3 codes are always exactly three letters.
        builder.Property(e => e.ValueCurrencyCode).HasMaxLength(3);

        // Wave 4: the EntityReference/UserReference target pair. Same width and same paired,
        // non-unique index as EntityFieldValueConfiguration's -- both tables get it, because the
        // read cutover is off in every environment, so this table remains the live read source
        // everywhere. See that file's identical comment for why the index is on the pair.
        builder.Property(e => e.ValueTargetEntityTypeKey).HasMaxLength(100);
        builder.HasIndex(e => new { e.ValueTargetEntityTypeKey, e.ValueTargetEntityId });

        // One row per (tenant, entity type, owner record, field definition).
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.EntityTypeKey,
                e.OwnerEntityId,
                e.CustomFieldId,
            })
            .IsUnique();

        // Supports cascade-purge when a definition is hard-deleted by the
        // soft-delete cleanup job, and "is this definition in use" checks.
        builder.HasIndex(e => e.CustomFieldId);

        builder
            .HasOne(e => e.CustomFieldNavigation)
            .WithMany()
            .HasForeignKey(e => e.CustomFieldId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
