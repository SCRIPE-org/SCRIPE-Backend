using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integrations.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ApiKeyUsageLogConfiguration : IEntityTypeConfiguration<ApiKeyUsageLog>
{
    public void Configure(EntityTypeBuilder<ApiKeyUsageLog> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Endpoint).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Method).HasMaxLength(10).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(50);
        builder.Property(x => x.RequestedAt).IsRequired();

        // Index for direct RLS tenant filtering
        builder.HasIndex(x => x.TenantId).HasDatabaseName("IX_ak_usage_logs_tenant_id");
        // Index for efficient cleanup job (delete where RequestedAt < cutoff)
        builder.HasIndex(x => x.RequestedAt);
        // Index for efficient per-key queries
        builder.HasIndex(x => new { x.ApiKeyId, x.RequestedAt });

        builder
            .HasOne(x => x.ApiKey)
            .WithMany(x => x.UsageLogs)
            .HasForeignKey(x => x.ApiKeyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
