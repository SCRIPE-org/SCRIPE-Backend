using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataTransfer.Infrastructure.Persistence.Configurations;

public sealed class ExternalLegacyKeyMapConfiguration : IEntityTypeConfiguration<ExternalLegacyKeyMap>
{
    public void Configure(EntityTypeBuilder<ExternalLegacyKeyMap> builder)
    {
        builder.ToTable("external_legacy_key_maps", "datatransfer");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntityKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ExternalKey).HasMaxLength(200).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.EntityKey, x.ExternalKey });
        builder.HasIndex(x => new { x.TenantId, x.EntityKey, x.InternalEntityId });
    }
}
