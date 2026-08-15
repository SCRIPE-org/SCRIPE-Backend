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

        // Restrict, not Cascade: EntityFieldValues already has a cascade path to
        // FieldDefinitions via FieldVersionId -> FieldVersions -> FieldDefinitionId
        // (Task 4's FK). A second direct Cascade path here makes SQL Server reject
        // the schema at DDL time ("may cause cycles or multiple cascade paths",
        // error 1785) -- PostgreSql/Oracle don't enforce this, so it only surfaces
        // against SqlServer. Real-world behavior is unchanged: deleting a
        // FieldDefinition still transitively deletes its EntityFieldValues rows via
        // the FieldVersion cascade; this FK just stops being the path SQL Server is
        // asked to validate as a second, redundant cascade route.
        builder.HasOne(v => v.FieldDefinitionNavigation)
            .WithMany()
            .HasForeignKey(v => v.FieldDefinitionId)
            .OnDelete(DeleteBehavior.Restrict)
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
