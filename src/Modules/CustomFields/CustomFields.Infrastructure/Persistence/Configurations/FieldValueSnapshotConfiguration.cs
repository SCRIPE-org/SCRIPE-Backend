using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for FieldValueSnapshot (P-9).
///
/// Two indexes and no foreign keys, both deliberate. The indexes serve the only two operations this
/// table has: roll back one job run, and purge what has expired. There is no third query because
/// there is no read path.
/// </summary>
public sealed class FieldValueSnapshotConfiguration : IEntityTypeConfiguration<FieldValueSnapshot>
{
    public void Configure(EntityTypeBuilder<FieldValueSnapshot> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.JobRunId).IsRequired();
        builder.Property(s => s.EntityFieldValueId).IsRequired();
        builder.Property(s => s.FieldDefinitionId).IsRequired();
        builder.Property(s => s.CapturedAtUtc).IsRequired();
        builder.Property(s => s.ExpiresAtUtc).IsRequired();

        // No HasMaxLength: the payload mirrors value columns that include LongText at 10,000
        // characters, so this must be unbounded text on every provider. Same treatment as
        // FieldVersion.ConfigJson, and for the same reason.
        builder.Property(s => s.PriorStateJson).IsRequired();

        // NO foreign key to EntityFieldValue, and none to FieldDefinition. A rollback has to work
        // after the value row was deleted -- that is precisely one of the states it exists to undo --
        // and an FK would either block that delete or cascade these rows away exactly when they are
        // needed. Referential integrity is not the goal here; surviving the change is.

        builder.HasIndex(s => s.TenantId);

        // "Undo run X" -- the rollback read, and the only reason this table has a shape at all.
        builder.HasIndex(s => s.JobRunId);

        // The purge job scans by expiry. Kept separate from JobRunId rather than composite, because
        // the two queries share no leading column.
        builder.HasIndex(s => s.ExpiresAtUtc);
    }
}
