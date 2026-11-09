using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class ExtensibleEntityTypeConfiguration
    : IEntityTypeConfiguration<ExtensibleEntityType>
{
    public void Configure(EntityTypeBuilder<ExtensibleEntityType> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Key).IsRequired().HasMaxLength(100);
        builder.Property(t => t.OwningModule).IsRequired().HasMaxLength(100);
        builder.Property(t => t.DisplayNameEn).IsRequired().HasMaxLength(200);
        builder.Property(t => t.DisplayNameAr).IsRequired().HasMaxLength(200);
        builder.Property(t => t.PermissionResource).IsRequired().HasMaxLength(100);

        builder.Property(t => t.ConcurrencyStamp).IsConcurrencyToken();

        // No tenant filter: this entity is deliberately not ITenantAwareEntity
        // (platform-level catalog, not tenant-owned data) -- see the entity's
        // own doc comment.
        builder.HasIndex(t => t.Key).IsUnique();
    }
}
