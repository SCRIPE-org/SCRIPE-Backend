using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginInstallation entity. Enforces unique (TenantId, PluginDefinitionId) constraint and configures FK relationships.</summary>
public class PluginInstallationConfiguration : IEntityTypeConfiguration<PluginInstallation>
{
    public void Configure(EntityTypeBuilder<PluginInstallation> builder)
    {
        builder.ToTable("PluginInstallations");

        builder.Property(x => x.SettingsJson).HasColumnType("nvarchar(max)");

        builder.HasIndex(x => new { x.TenantId, x.PluginDefinitionId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.PluginVersion)
            .WithMany(x => x.Installations)
            .HasForeignKey(x => x.PluginVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.PermissionGrants)
            .WithOne(x => x.PluginInstallation)
            .HasForeignKey(x => x.PluginInstallationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.DataEntries)
            .WithOne(x => x.PluginInstallation)
            .HasForeignKey(x => x.PluginInstallationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
