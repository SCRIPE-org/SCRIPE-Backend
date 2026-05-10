using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

public class PluginApiKeyConfiguration : IEntityTypeConfiguration<PluginApiKey>
{
    public void Configure(EntityTypeBuilder<PluginApiKey> builder)
    {
        builder.ToTable("PluginApiKeys");

        builder.Property(x => x.KeyHash).HasMaxLength(100).IsRequired();
        builder.Property(x => x.KeyPrefix).HasMaxLength(20).IsRequired();

        builder.HasIndex(x => x.KeyHash).IsUnique();
        builder.HasIndex(x => new { x.PluginInstallationId, x.TenantId });
    }
}
