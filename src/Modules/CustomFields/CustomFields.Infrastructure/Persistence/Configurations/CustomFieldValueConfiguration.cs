using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CustomFields.Domain.Entities;

namespace CustomFields.Infrastructure.Persistence.Configurations;

public class CustomFieldValueConfiguration : IEntityTypeConfiguration<CustomFieldValue>
{
    public void Configure(EntityTypeBuilder<CustomFieldValue> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.EntityTypeKey)
            .IsRequired()
            .HasMaxLength(100);

        // Matches CustomField.Options's width -- already proven on all three
        // providers by an existing shipped migration.
        builder.Property(e => e.ValueText)
            .HasMaxLength(4000);

        // Explicit precision: SqlServer/PostgreSql/Oracle default differently.
        builder.Property(e => e.ValueNumber)
            .HasPrecision(18, 6);

        // One row per (tenant, entity type, owner record, field definition).
        builder.HasIndex(e => new { e.TenantId, e.EntityTypeKey, e.OwnerEntityId, e.CustomFieldId })
            .IsUnique();

        // Supports cascade-purge when a definition is hard-deleted by the
        // soft-delete cleanup job, and "is this definition in use" checks.
        builder.HasIndex(e => e.CustomFieldId);

        builder.HasOne(e => e.CustomFieldNavigation)
            .WithMany()
            .HasForeignKey(e => e.CustomFieldId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
