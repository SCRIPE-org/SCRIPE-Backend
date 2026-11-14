using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataTransfer.Infrastructure.Persistence.Configurations;

public sealed class SavedMappingPresetConfiguration : IEntityTypeConfiguration<SavedMappingPreset>
{
    public void Configure(EntityTypeBuilder<SavedMappingPreset> builder)
    {
        builder.ToTable("saved_mapping_presets", "datatransfer");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntityKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ImportMode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.MappingJson).HasMaxLength(16000).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => new { x.TenantId, x.EntityKey, x.Name });
    }
}
