using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataTransfer.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core entity configuration for <see cref="SavedMappingPreset"/> in schema <c>datatransfer</c>.
/// </summary>
public sealed class SavedMappingPresetConfiguration : IEntityTypeConfiguration<SavedMappingPreset>
{
    /// <summary>Configures columns, concurrency tokens, and indexes for <see cref="SavedMappingPreset"/>.</summary>
    /// <param name="builder">Entity type builder for <see cref="SavedMappingPreset"/>.</param>
    public void Configure(EntityTypeBuilder<SavedMappingPreset> builder)
    {
        builder.ToTable("saved_mapping_presets", "datatransfer");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntityKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ImportMode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.MappingJson).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasIndex(x => new
        {
            x.TenantId,
            x.EntityKey,
            x.Name,
        });
    }
}
