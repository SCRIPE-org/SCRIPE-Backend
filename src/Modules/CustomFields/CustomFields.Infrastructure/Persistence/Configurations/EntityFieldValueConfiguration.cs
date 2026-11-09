using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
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

        // Wave 3.1 Task 3 (ruling R7): house precedent width, matches
        // AvailabilityCalendarConfiguration.cs/AvailabilityExceptionConfiguration.cs/
        // BlackoutConfiguration.cs/MaintenanceBlockConfiguration.cs/
        // FacilityResourceProfileConfiguration.cs's TimeZoneId column exactly. Far under
        // Oracle's 4000-char CLOB cliff (DatabaseConventions.cs); the longest real IANA id
        // is ~32 characters.
        builder.Property(v => v.ValueTimeZoneId).HasMaxLength(100);

        // Wave 3.1 Task 3 (ruling R8): deliberately NO HasMaxLength -- a null/unbounded max
        // length is what makes DatabaseConventions.cs's Oracle string branch render CLOB
        // instead of VARCHAR2. Do not add a length here without re-reading R8 first.
        builder.Property(v => v.ValueLongText);

        // Wave 3.3 Backend Task A (ruling R2): ISO 4217 alpha-3 codes are always exactly
        // three letters -- tighter than ValueTimeZoneId's 100 above. HasMaxLength(3) is what
        // routes this through DatabaseConventions.cs's Oracle string branch as VARCHAR2(3),
        // not CLOB (same mechanism ValueTimeZoneId's comment above already documents).
        builder.Property(v => v.ValueCurrencyCode).HasMaxLength(3);

        // Wave 4: the EntityReference/UserReference target pair. HasMaxLength(100) on the key
        // matches EntityTypeKey's own width above exactly -- an entity-type key is the same kind of
        // string whichever column it sits in -- and it is what routes this through
        // DatabaseConventions.cs's Oracle string branch as VARCHAR2(100) rather than CLOB (the same
        // mechanism ValueTimeZoneId's comment above documents). The id needs no configuration: a
        // nullable Guid maps cleanly on all three providers with no precision/length decision to
        // make. Deliberately NO foreign key on either column: the target lives in another module's
        // DbContext, and a cross-module FK is forbidden by this codebase's architecture (the same
        // reason OwnerEntityId has none).
        builder.Property(v => v.ValueTargetEntityTypeKey).HasMaxLength(100);

        // Indexed as a PAIR, not individually, and non-unique. This is the "what still points at
        // this record" query -- the one EntityReferenceCleanupService runs (via
        // EntityDeletedEventHandler) to find and clear dangling references when a target row is
        // deleted (see EntityReferenceValueTypeHandler's own doc comment for the full mechanism). A
        // single-column index on the key alone would be near-useless (a handful of distinct values
        // across the whole table); the id alone cannot be looked up without its type, because two
        // modules may legally mint the same Guid. Column order puts the key first so the index also
        // serves "every reference to anything of this type".
        builder.HasIndex(v => new { v.ValueTargetEntityTypeKey, v.ValueTargetEntityId });

        builder.Property(v => v.ConcurrencyStamp).IsConcurrencyToken();

        // NoAction, not Restrict: EntityFieldValues already has a cascade path to
        // FieldDefinitions via FieldVersionId -> FieldVersions -> FieldDefinitionId
        // (Task 4's FK). A second Cascade path here made SQL Server reject the
        // schema at DDL time ("may cause cycles or multiple cascade paths", error
        // 1785); Restrict (this FK's first fix) resolved that, but Restrict emits
        // a real ON DELETE RESTRICT at the DB level, distinct from NO ACTION and
        // not deferrable on PostgreSql -- switching to NoAction is the maximally
        // passive, provider-uniform choice with no such edge case. Real-world
        // behavior is unchanged: deleting a FieldDefinition still transitively
        // deletes its EntityFieldValues rows via the FieldVersion cascade; this FK
        // simply isn't the path any provider is asked to enforce anything on.
        builder
            .HasOne(v => v.FieldDefinitionNavigation)
            .WithMany()
            .HasForeignKey(v => v.FieldDefinitionId)
            .OnDelete(DeleteBehavior.NoAction)
            .IsRequired();

        builder
            .HasOne(v => v.FieldVersionNavigation)
            .WithMany()
            .HasForeignKey(v => v.FieldVersionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        // ClientSetNull, not SetNull: FieldVersion already has TWO cascading paths
        // to EntityFieldValues -- direct (Cascade, above) and indirect via
        // FieldVersion -> FieldOption (Cascade) -> this FK. SQL Server counts
        // SET NULL as a cascading action for its multiple-cascade-paths check
        // (error 1785), same as CASCADE, so this second path was equally invalid.
        // ClientSetNull is EF Core's own documented default for optional
        // relationships specifically to avoid this: it emits ON DELETE NO ACTION
        // at the DB level (not counted by SQL Server's check) while still nulling
        // ValueOptionId on any EntityFieldValue rows tracked in the SAME DbContext
        // as the FieldOption's deletion -- the intent from the original comment
        // ("a deleted option nulls out the reference rather than destroying value
        // history") is preserved for every path this module's own handlers take
        // (soft-delete, not raw SQL), just not for an out-of-band bulk delete
        // bypassing EF's change tracker.
        builder
            .HasOne(v => v.ValueOptionNavigation)
            .WithMany()
            .HasForeignKey(v => v.ValueOptionId)
            .OnDelete(DeleteBehavior.ClientSetNull);

        builder.HasIndex(v => v.TenantId);
        // Supports cascade-purge / is-this-definition-in-use checks, same
        // reasoning as CustomFieldValueConfiguration's non-unique CustomFieldId index.
        builder.HasIndex(v => v.FieldDefinitionId);
        builder.HasIndex(v => v.FieldVersionId);
        builder.HasIndex(v => v.ValueOptionId);
        // One row per (tenant, entity type, owner record, field definition) --
        // same shape as CustomFieldValueConfiguration's composite unique index.
        builder
            .HasIndex(v => new
            {
                v.TenantId,
                v.EntityTypeKey,
                v.OwnerEntityId,
                v.FieldDefinitionId,
            })
            .IsUnique();
    }
}
