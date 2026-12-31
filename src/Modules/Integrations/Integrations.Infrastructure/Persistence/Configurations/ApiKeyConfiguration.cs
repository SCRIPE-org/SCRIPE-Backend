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
        builder.Property(x => x.Scopes).HasMaxLength(2000).IsRequired().IsConcurrencyToken();

        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.LastUsedFromIp).HasMaxLength(50);

        builder
            .Property(x => x.Environment)
            .HasDefaultValue(ApiKeyEnvironment.Production)
            .IsRequired();
        builder.Property(x => x.UseCase).HasMaxLength(50);
        builder.Property(x => x.IconKey).HasMaxLength(50);
        builder.Property(x => x.IconColor).HasMaxLength(32);
        builder.Property(x => x.AllowedOrigins).HasMaxLength(2000);
        builder.Property(x => x.NotifyOnExpiry).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.NotifyOnUnusualActivity).HasDefaultValue(false).IsRequired();

        // Unbounded IpWhitelist to handle arbitrary CIDRs across all providers
        builder.Property(x => x.IpWhitelist);

        // Compare the credential loaded by the caller, including its retirement state.
        // Comparing the original scopes also prevents stale edits from restoring a removed grant.
        builder.Property(x => x.KeyHash).IsConcurrencyToken();
        builder.Property(x => x.RevokedAt).IsConcurrencyToken();
        builder.Property(x => x.IsDeleted).IsConcurrencyToken();

        builder.HasIndex(x => x.KeyHash).IsUnique();
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Prefix });
        builder.HasIndex(x => new { x.TenantId, x.OwnerUserId });
    }
}
