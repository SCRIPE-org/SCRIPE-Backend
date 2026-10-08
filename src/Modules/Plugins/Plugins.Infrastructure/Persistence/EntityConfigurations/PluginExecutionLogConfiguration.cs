using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence.EntityConfigurations;

/// <summary>EF Core configuration for the PluginExecutionLog entity. Indexes on InstallationId and TenantId for efficient log querying.</summary>
/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PluginExecutionLogConfiguration : IEntityTypeConfiguration<PluginExecutionLog>
{
    public void Configure(EntityTypeBuilder<PluginExecutionLog> builder)
    {
        builder.Property(x => x.Endpoint).HasMaxLength(500).IsRequired();
        builder.Property(x => x.HttpMethod).HasMaxLength(10).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);

        builder.HasIndex(x => new { x.PluginInstallationId, x.ExecutedAt });
        builder.HasIndex(x => x.TenantId);

        // Execution logs are append-only â€” no soft delete
        builder.HasQueryFilter(x => true);
    }
}
