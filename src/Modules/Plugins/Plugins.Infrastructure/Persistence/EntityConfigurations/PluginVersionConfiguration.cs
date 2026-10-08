using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginVersion entity. Configures version string, release notes, and FK to PluginDefinition.</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PluginVersionConfiguration : IEntityTypeConfiguration<PluginVersion>
{
    public void Configure(EntityTypeBuilder<PluginVersion> builder)
    {
        builder.Property(x => x.Version).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ReleaseNotes).HasMaxLength(2000);
        builder.Property(x => x.ReleaseNotesAr).HasMaxLength(2000);
        builder.Property(x => x.ManifestJson).HasMaxLength(4000).IsRequired();

        builder.HasIndex(x => new { x.PluginDefinitionId, x.Version }).IsUnique();
        builder.HasIndex(x => new { x.PluginDefinitionId, x.IsLatest });
    }
}
