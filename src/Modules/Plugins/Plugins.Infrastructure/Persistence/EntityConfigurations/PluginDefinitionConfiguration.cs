using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginDefinition entity. Enforces unique Key index, bilingual name constraints, and manifest size limits.</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PluginDefinitionConfiguration : IEntityTypeConfiguration<PluginDefinition>
{
    public void Configure(EntityTypeBuilder<PluginDefinition> builder)
    {
        builder.Property(x => x.Key).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.DescriptionAr).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.ManifestJson).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.IconUrl).HasMaxLength(500);
        builder.Property(x => x.ScreenshotsJson);
        builder.Property(x => x.WorkspaceKey).HasMaxLength(100);
        builder.Property(x => x.AssemblyName).HasMaxLength(300);
        builder.Property(x => x.EntryPointType).HasMaxLength(500);
        builder.Property(x => x.BaseUrl).HasMaxLength(500);
        builder.Property(x => x.FrontendUrl).HasMaxLength(500);
        builder.Property(x => x.WebhookUrl).HasMaxLength(500);

        builder.HasIndex(x => x.Key).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.Tier);
        builder.HasIndex(x => x.DeveloperTenantId);

        builder
            .HasMany(x => x.Versions)
            .WithOne(x => x.PluginDefinition)
            .HasForeignKey(x => x.PluginDefinitionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(x => x.Installations)
            .WithOne(x => x.PluginDefinition)
            .HasForeignKey(x => x.PluginDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
