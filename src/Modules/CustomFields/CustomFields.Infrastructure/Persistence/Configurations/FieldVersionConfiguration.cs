using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class FieldVersionConfiguration : IEntityTypeConfiguration<FieldVersion>
{
    public void Configure(EntityTypeBuilder<FieldVersion> builder)
    {
        builder.HasKey(v => v.Id);

        builder.Property(v => v.ValueType).IsRequired();
        builder.Property(v => v.Status).IsRequired();
        builder.Property(v => v.PlaceholderEn).HasMaxLength(200);
        builder.Property(v => v.PlaceholderAr).HasMaxLength(200);
        builder.Property(v => v.CorrelationId).HasMaxLength(100);
        // ConfigJson deliberately has no HasMaxLength -- unbounded text
        // (nvarchar(max)/text/CLOB per provider), same reasoning as the
        // entity's own doc comment.

        builder.Property(v => v.ConcurrencyStamp).IsConcurrencyToken();

        // Same module and DbContext, so a real FK is legal here -- same
        // Cascade convention as CustomFieldValueConfiguration's FK to CustomField.
        builder
            .HasOne(v => v.FieldDefinitionNavigation)
            .WithMany()
            .HasForeignKey(v => v.FieldDefinitionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        // P-4: optional binding to a shared option-set version. NoAction, NOT Cascade: this table
        // already has a cascading FK from FieldDefinition, and a second cascade path
        // (OptionSet -> OptionSetVersion -> here) would converge on this table and produce the SQL
        // Server error 1785 that EntityFieldValueOptionConfiguration documents at length. Deleting a
        // set version that fields are still bound to is refused by the database, which is the
        // correct outcome -- unbinding is an explicit admin action, not a side effect.
        builder
            .HasOne<OptionSetVersion>()
            .WithMany()
            .HasForeignKey(v => v.OptionSetVersionId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(v => v.TenantId);
        builder.HasIndex(v => new { v.FieldDefinitionId, v.VersionNumber }).IsUnique();
        // Supports "which versions are bound to this set version" for the rebind and unbind paths.
        builder.HasIndex(v => v.OptionSetVersionId);
        // Supports "get the currently Published version for this definition" lookups.
        builder.HasIndex(v => new { v.FieldDefinitionId, v.Status });
    }
}
