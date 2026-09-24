using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CustomFields.Domain.Entities;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity configuration for CustomFieldTenantEncryptionKey.
/// </summary>
public class CustomFieldTenantEncryptionKeyConfiguration : IEntityTypeConfiguration<CustomFieldTenantEncryptionKey>
{
    public void Configure(EntityTypeBuilder<CustomFieldTenantEncryptionKey> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.TenantCode)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(e => e.TenantCode);

        builder.Property(e => e.EncryptedTenantSecret)
            .HasMaxLength(4000);

        builder.Property(e => e.ExternalKeyArn)
            .HasMaxLength(500);

        builder.Property(e => e.LastRotatedBy)
            .HasMaxLength(200);

        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.RowVersion)
            .IsRowVersion();
    }
}
