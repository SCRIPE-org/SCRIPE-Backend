using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

public sealed class FieldGroupConfiguration : IEntityTypeConfiguration<FieldGroup>
{
    public void Configure(EntityTypeBuilder<FieldGroup> builder)
    {
        builder.HasKey(g => g.Id);

        builder.Property(g => g.EntityTypeKey).IsRequired().HasMaxLength(100);
        builder.Property(g => g.LabelEn).IsRequired().HasMaxLength(200);
        builder.Property(g => g.LabelAr).HasMaxLength(200);

        builder.Property(g => g.ConcurrencyStamp).IsConcurrencyToken();

        // Global tenant filter runs on every read -- same convention as CustomFieldConfiguration.
        builder.HasIndex(g => g.TenantId);
        builder.HasIndex(g => new { g.TenantId, g.EntityTypeKey });
    }
}
