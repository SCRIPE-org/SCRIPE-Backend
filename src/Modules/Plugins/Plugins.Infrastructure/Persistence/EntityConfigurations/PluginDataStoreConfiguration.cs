using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginDataStore entity. Configures composite unique index on (InstallationId, Namespace, Key).</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PluginDataStoreConfiguration : IEntityTypeConfiguration<PluginDataStore>
{
    public void Configure(EntityTypeBuilder<PluginDataStore> builder)
    {
        builder.Property(x => x.Namespace).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Key).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ValueJson).HasMaxLength(4000).IsRequired();

        builder
            .HasIndex(x => new
            {
                x.PluginInstallationId,
                x.Namespace,
                x.Key,
            })
            .IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.PluginInstallationId });
    }
}
