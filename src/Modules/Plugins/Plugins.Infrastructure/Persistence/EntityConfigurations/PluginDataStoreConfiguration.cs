using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginDataStore entity. Configures composite unique index on (InstallationId, Namespace, Key).</summary>
public class PluginDataStoreConfiguration : IEntityTypeConfiguration<PluginDataStore>
{
    public void Configure(EntityTypeBuilder<PluginDataStore> builder)
    {
        builder.ToTable("PluginDataStores");

        builder.Property(x => x.Namespace).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Key).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ValueJson).HasColumnType("nvarchar(max)").IsRequired();

        builder.HasIndex(x => new { x.PluginInstallationId, x.Namespace, x.Key }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.PluginInstallationId });
    }
}
