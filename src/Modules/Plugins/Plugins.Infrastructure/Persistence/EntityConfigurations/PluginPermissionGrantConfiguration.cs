using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginPermissionGrant entity. Enforces unique (InstallationId, Permission) constraint.</summary>
public class PluginPermissionGrantConfiguration : IEntityTypeConfiguration<PluginPermissionGrant>
{
    public void Configure(EntityTypeBuilder<PluginPermissionGrant> builder)
    {
        builder.ToTable("PluginPermissionGrants");

        builder.Property(x => x.Permission).HasMaxLength(200).IsRequired();

        builder.HasIndex(x => new { x.PluginInstallationId, x.Permission }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}
