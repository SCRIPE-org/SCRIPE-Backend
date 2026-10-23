using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integrations.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Prefix).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Scopes).HasMaxLength(2000).IsRequired();

        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.LastUsedFromIp).HasMaxLength(50);

        // Unbounded IpWhitelist to handle arbitrary CIDRs across all providers
        builder.Property(x => x.IpWhitelist);

        builder.HasIndex(x => x.KeyHash).IsUnique();
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Prefix });
    }
}
