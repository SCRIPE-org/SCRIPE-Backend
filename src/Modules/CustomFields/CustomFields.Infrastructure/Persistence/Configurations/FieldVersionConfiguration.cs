using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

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
        builder.HasOne(v => v.FieldDefinitionNavigation)
            .WithMany()
            .HasForeignKey(v => v.FieldDefinitionId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasIndex(v => v.TenantId);
        builder.HasIndex(v => new { v.FieldDefinitionId, v.VersionNumber }).IsUnique();
        // Supports "get the currently Published version for this definition" lookups.
        builder.HasIndex(v => new { v.FieldDefinitionId, v.Status });
    }
}
