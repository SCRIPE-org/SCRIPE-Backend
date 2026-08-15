using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CustomFields.Domain.Entities;

namespace CustomFields.Infrastructure.Persistence.Configurations;

public class CustomFieldConfiguration : IEntityTypeConfiguration<CustomField>
{
    public void Configure(EntityTypeBuilder<CustomField> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read).
        builder.HasIndex(e => e.TenantId);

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

        // A machine key is unique per tenant + entity type. TenantId is included so
        // the same key can exist in different tenants (null tenant = system-level).
        builder.HasIndex(e => new { e.TenantId, e.EntityTypeKey, e.Key })
            .IsUnique();
    }
}
