using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class FieldDefinitionConfiguration : IEntityTypeConfiguration<FieldDefinition>
{
    public void Configure(EntityTypeBuilder<FieldDefinition> builder)
    {
        builder.HasKey(d => d.Id);

        builder.Property(d => d.EntityTypeKey).IsRequired().HasMaxLength(100);
        builder.Property(d => d.StableKey).IsRequired().HasMaxLength(100);
        builder.Property(d => d.LabelEn).IsRequired().HasMaxLength(200);
        builder.Property(d => d.LabelAr).HasMaxLength(200);
        builder.Property(d => d.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(d => d.Status).IsRequired();
        builder.Property(d => d.Sensitivity).IsRequired();
        builder.Property(d => d.CorrelationId).HasMaxLength(100);

        builder.Property(d => d.ConcurrencyStamp).IsConcurrencyToken();

        // Optional grouping: a deleted/missing group just leaves the field
        // ungrouped, never blocks or cascades -- see FieldGroup's doc comment.
        builder
            .HasOne<FieldGroup>()
            .WithMany()
            .HasForeignKey(d => d.FieldGroupId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(d => d.TenantId);

        // Same composite-unique shape as CustomFieldConfiguration's
        // (TenantId, EntityTypeKey, Key) index -- StableKey is this table's
        // equivalent of CustomField.Key.
        builder
            .HasIndex(d => new
            {
                d.TenantId,
                d.EntityTypeKey,
                d.StableKey,
            })
            .IsUnique();
    }
}
