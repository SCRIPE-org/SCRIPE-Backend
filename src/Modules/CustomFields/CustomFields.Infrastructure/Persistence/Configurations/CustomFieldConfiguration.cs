using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CustomFields.Domain.Entities;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class CustomFieldConfiguration : IEntityTypeConfiguration<CustomField>
{
    public void Configure(EntityTypeBuilder<CustomField> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);
        builder.Property(e => e.IsGloballyAvailable)
            .IsRequired()
            // Fail-closed scope default: a new definition is never globally available unless
            // explicitly published as Global. Tenant-owned rows must always be false -- the
            // per-provider check constraints configured in CustomFieldsDbContext enforce that
            // invariant in the schema itself, and the CorrectCustomFieldScopeSemantics
            // migration repairs historical tenant rows before adding those constraints.
            .HasDefaultValue(false);

        builder.Property(e => e.EntityTypeKey)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Key)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.LabelEn)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.LabelAr)
            .HasMaxLength(200);

        builder.Property(e => e.PlaceholderEn)
            .HasMaxLength(200);

        builder.Property(e => e.PlaceholderAr)
            .HasMaxLength(200);

        builder.Property(e => e.ValueType)
            .IsRequired();

        builder.Property(e => e.Options)
            .HasMaxLength(4000);

        // Same cap as Options: the two are positionally aligned lists of the same length, so a
        // different limit would let the Arabic list be truncated at a different entry than its English
        // counterpart -- silently misaligning every option after the cut.
        builder.Property(e => e.OptionsAr)
            .HasMaxLength(4000);

        // Wave 6 ruling R10: the classification write path. Both are mapped explicitly rather than
        // left to convention so the defaults are visible at the schema level -- IsExportable defaults
        // TRUE (see the entity's own doc comment for why false would reproduce the very defect R10
        // found), Sensitivity defaults to None. Stored as the enum's int, matching how the twin
        // landing column on FieldDefinition already stores it.
        builder.Property(e => e.Sensitivity)
            .IsRequired()
            .HasDefaultValue(CustomFields.Domain.Enums.FieldSensitivity.None);

        builder.Property(e => e.IsExportable)
            .IsRequired()
            .HasDefaultValue(true);

        // Wave 2 Step 2.5 (ruling D1): a narrow nullable column pair on the still-live
        // CustomField table, mirroring how Options already works for Select. Deliberately
        // NOT mirrored onto FieldDefinition/FieldVersion -- ConfigJson is forbidden by D1,
        // and this makes ValidatorKind/ValidatorParam the module's first unmirrored
        // CustomField columns. Must be carried forward if Step 1.5 Part B drops these.
        builder.Property(e => e.ValidatorKind);                     // nullable: no IsRequired(), no HasConversion -- house pattern is int (matches ValueType above)
        builder.Property(e => e.ValidatorParam).HasMaxLength(4000); // R1: load-bearing -- Oracle emits CLOB above 4000 or when null (DatabaseConventions.cs), invisible on the other two providers

        // Wave 4 follow-up: the per-definition reference target pin. Same narrow-nullable-column
        // shape as ValidatorKind/ValidatorParam above and, like them, deliberately unmirrored onto
        // FieldDefinition/FieldVersion -- see the entity's own doc comment for the three findings that
        // ruled FieldVersion.ConfigJson out as its home. HasMaxLength(100) matches EntityTypeKey
        // above, because this column holds the same kind of value: a registry entity-type key. No
        // index -- nothing queries fields BY their target type, only the other way round.
        builder.Property(e => e.ReferenceTargetEntityTypeKey).HasMaxLength(100);

        // A machine key is unique per tenant + entity type. TenantId is included so
        // the same key can exist in different tenants (null tenant = system-level).
        builder.HasIndex(e => new { e.TenantId, e.EntityTypeKey, e.Key })
            .IsUnique();
    }
}
