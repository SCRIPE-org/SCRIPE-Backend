using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integrations.Infrastructure.Persistence.Configurations;

public class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("ApiKeys");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Prefix).HasMaxLength(10).IsRequired();
        builder.Property(x => x.KeyHash).HasMaxLength(100).IsRequired();
        
        // Unbounded Scopes to handle arbitrarily large numbers of permissions across all providers:
        // - SQL Server: nvarchar(max)
        // - PostgreSQL: text
        // - Oracle: nclob/clob
        builder.Property(x => x.Scopes).IsRequired();

        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.LastUsedFromIp).HasMaxLength(50);
        
        // Unbounded IpWhitelist to handle arbitrary CIDRs across all providers
        builder.Property(x => x.IpWhitelist);

        builder.HasIndex(x => x.KeyHash).IsUnique();
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Prefix });
    }
}
