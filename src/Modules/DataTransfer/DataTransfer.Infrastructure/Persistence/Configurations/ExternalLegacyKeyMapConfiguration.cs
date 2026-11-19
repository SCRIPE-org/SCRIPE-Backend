using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataTransfer.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core entity configuration for <see cref="ExternalLegacyKeyMap"/> in schema <c>datatransfer</c>.
/// </summary>
public sealed class ExternalLegacyKeyMapConfiguration
    : IEntityTypeConfiguration<ExternalLegacyKeyMap>
{
    /// <summary>Configures columns and lookup indexes for <see cref="ExternalLegacyKeyMap"/>.</summary>
    /// <param name="builder">Entity type builder for <see cref="ExternalLegacyKeyMap"/>.</param>
    public void Configure(EntityTypeBuilder<ExternalLegacyKeyMap> builder)
    {
        builder.ToTable("external_legacy_key_maps", "datatransfer");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntityKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ExternalKey).HasMaxLength(200).IsRequired();

        builder
            .HasIndex(x => new
            {
                x.TenantId,
                x.EntityKey,
                x.ExternalKey,
            })
            .IsUnique();
        builder.HasIndex(x => new
        {
            x.TenantId,
            x.EntityKey,
            x.InternalEntityId,
        });
    }
}
