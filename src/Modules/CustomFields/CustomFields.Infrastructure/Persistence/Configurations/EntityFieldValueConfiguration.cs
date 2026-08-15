using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

public sealed class EntityFieldValueConfiguration : IEntityTypeConfiguration<EntityFieldValue>
{
    public void Configure(EntityTypeBuilder<EntityFieldValue> builder)
    {
        builder.HasKey(v => v.Id);

        builder.Property(v => v.EntityTypeKey).IsRequired().HasMaxLength(100);
        // Same width as CustomFieldValueConfiguration's ValueText -- already
        // proven on all three providers by an existing shipped migration.
        builder.Property(v => v.ValueText).HasMaxLength(4000);
        // Explicit precision: SqlServer/PostgreSql/Oracle default differently.
        builder.Property(v => v.ValueNumber).HasPrecision(18, 6);

        builder.Property(v => v.ConcurrencyStamp).IsConcurrencyToken();

        // Same module and DbContext, so real FKs are legal here -- same
        // Cascade convention as CustomFieldValueConfiguration's FK to
        // CustomField (a value row is retired when its defining schema is
        // hard-deleted by the soft-delete cleanup job).
        builder.HasOne(v => v.FieldDefinitionNavigation)
            .WithMany()
            .HasForeignKey(v => v.FieldDefinitionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasOne(v => v.FieldVersionNavigation)
            .WithMany()
            .HasForeignKey(v => v.FieldVersionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        // A deleted option nulls out the reference on stored values rather
        // than destroying value history -- matches design spec §4.4's
        // "deactivate, don't delete, an option that's in use" philosophy.
        builder.HasOne(v => v.ValueOptionNavigation)
            .WithMany()
            .HasForeignKey(v => v.ValueOptionId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(v => v.TenantId);
        // Supports cascade-purge / is-this-definition-in-use checks, same
        // reasoning as CustomFieldValueConfiguration's non-unique CustomFieldId index.
        builder.HasIndex(v => v.FieldDefinitionId);
        builder.HasIndex(v => v.FieldVersionId);
        builder.HasIndex(v => v.ValueOptionId);
        // One row per (tenant, entity type, owner record, field definition) --
        // same shape as CustomFieldValueConfiguration's composite unique index.
        builder.HasIndex(v => new { v.TenantId, v.EntityTypeKey, v.OwnerEntityId, v.FieldDefinitionId }).IsUnique();
    }
}
