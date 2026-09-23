using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CustomFields.Domain.Entities;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity configuration for CustomFieldEncryptionAuditLog.
/// </summary>
public class CustomFieldEncryptionAuditLogConfiguration : IEntityTypeConfiguration<CustomFieldEncryptionAuditLog>
{
    public void Configure(EntityTypeBuilder<CustomFieldEncryptionAuditLog> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.TenantCode)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Action)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.ActorId)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.IpAddress)
            .HasMaxLength(50);

        builder.Property(e => e.UserAgent)
            .HasMaxLength(500);

        builder.HasIndex(e => new { e.TenantId, e.FieldDefinitionId, e.Timestamp });
        builder.HasIndex(e => new { e.ActorId, e.Timestamp });
    }
}
