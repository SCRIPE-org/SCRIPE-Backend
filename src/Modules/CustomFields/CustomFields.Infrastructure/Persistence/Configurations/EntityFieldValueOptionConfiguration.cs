using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for EntityFieldValueOption (Wave 3.1 Task 3, ruling R1). Two FKs,
/// exactly one carrying a cascading delete action -- see the OnDelete comments below, and
/// reports/SCRIPE_CustomFields_Wave3.1_TierA_Pre_Plan_Analysis.md §3.3 for the full SQL
/// Server error-1785 trace this shape avoids (two prior instances of the same defect shape
/// already shipped and were each caught only by a whole-graph review, not a task-scoped one).
/// No FK to FieldVersion or FieldDefinition (ruling R3) -- a third FK would re-create the
/// same convergence. Every index and FK is named explicitly, to a deterministic name under
/// PostgreSql's 63-character identifier limit: this table's own default names would truncate
/// the same way the parent's composite unique index already does
/// (20260815235140_AddFieldDefinitionVersioningEntities.cs:279), and two distinct truncated
/// names colliding is a PostgreSql-only migration failure.
/// </summary>
public sealed class EntityFieldValueOptionConfiguration
    : IEntityTypeConfiguration<EntityFieldValueOption>
{
    public void Configure(EntityTypeBuilder<EntityFieldValueOption> builder)
    {
        builder.HasKey(o => o.Id);

        // Matches FieldOptionConfiguration.cs's LabelEn width exactly (D12's fallback carries
        // the same label this snapshots from).
        builder.Property(o => o.OptionLabelSnapshot).IsRequired().HasMaxLength(200);

        // Cascade: a child option row is a component of its parent value and is meaningless
        // without it. This is the one cascading path allowed to converge on this table --
        // it also preserves DeleteCustomFieldCommandHandler's existing purge route, which
        // already depends on the FieldVersion -> EntityFieldValue cascade reaching everything
        // hanging off a deleted definition.
        builder
            .HasOne(o => o.EntityFieldValueNavigation)
            .WithMany()
            .HasForeignKey(o => o.EntityFieldValueId)
            .HasConstraintName("FK_EntityFieldValueOptions_EntityFieldValueId")
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        // NoAction, not Cascade: FieldOption is already reachable from FieldVersion by its own
        // cascading path (FieldVersion -> FieldOption, Cascade), so a second Cascade here would
        // converge two cascading paths onto this table from the same FieldVersion ancestor --
        //   FieldVersion --Cascade--> EntityFieldValue --Cascade--> EntityFieldValueOption
        //   FieldVersion --Cascade--> FieldOption       --Cascade--> EntityFieldValueOption
        // SQL Server rejects that at DDL time with error 1785; PostgreSql and Oracle would
        // silently accept it. NoAction is the exact in-repo precedent set by
        // EntityFieldValueConfiguration.cs's FieldDefinitionId FK, chosen there as "the
        // maximally passive, provider-uniform choice" over Restrict. Real-world behavior is
        // unaffected today: nothing hard-deletes a FieldOption (surplus options are
        // Deactivated, never deleted -- FieldOptionConfiguration.cs's (FieldVersionId, Key)
        // unique index is unfiltered on every provider, which is exactly why reuse-by-position
        // rather than delete is the house convention). If SoftDeleteCleanupJob's retention
        // sweep ever reaches a FieldOption with live child rows, this FK now raises a real
        // violation instead of silently cascading away value history -- the correct failure
        // mode for a required reference, per R1.
        builder
            .HasOne(o => o.FieldOptionNavigation)
            .WithMany()
            .HasForeignKey(o => o.FieldOptionId)
            .HasConstraintName("FK_EntityFieldValueOptions_FieldOptionId")
            .OnDelete(DeleteBehavior.NoAction)
            .IsRequired();

        // One row per (parent value, selected option) -- also the app-level dedupe guard
        // against writing the same option twice for one MultiSelect value.
        builder
            .HasIndex(o => new { o.EntityFieldValueId, o.FieldOptionId })
            .IsUnique()
            .HasDatabaseName("IX_EntityFieldValueOptions_EntityFieldValueId_FieldOptionId");

        // Supports "is this option in use" checks, same reasoning as
        // EntityFieldValueConfiguration's non-unique ValueOptionId index.
        builder
            .HasIndex(o => o.FieldOptionId)
            .HasDatabaseName("IX_EntityFieldValueOptions_FieldOptionId");

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(o => o.TenantId).HasDatabaseName("IX_EntityFieldValueOptions_TenantId");
    }
}
