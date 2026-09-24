using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CustomFields.Domain.Entities;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity configuration for CustomFieldMigrationSession.
/// </summary>
public class CustomFieldMigrationSessionConfiguration : IEntityTypeConfiguration<CustomFieldMigrationSession>
{
    public void Configure(EntityTypeBuilder<CustomFieldMigrationSession> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.TenantCode)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.ErrorMessage)
            .HasMaxLength(2000);

        builder.HasIndex(e => new { e.TenantId, e.Status });
        builder.HasIndex(e => e.StartedAt);

        builder.Property(e => e.RowVersion)
            .IsRowVersion();
    }
}
