using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginApiKey entity. Defines table name, column constraints, and indexes.</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PluginApiKeyConfiguration : IEntityTypeConfiguration<PluginApiKey>
{
    public void Configure(EntityTypeBuilder<PluginApiKey> builder)
    {
        builder.Property(x => x.KeyHash).HasMaxLength(100).IsRequired();
        builder.Property(x => x.KeyPrefix).HasMaxLength(20).IsRequired();

        builder.HasIndex(x => x.KeyHash).IsUnique();
        builder.HasIndex(x => new { x.PluginInstallationId, x.TenantId });
    }
}
