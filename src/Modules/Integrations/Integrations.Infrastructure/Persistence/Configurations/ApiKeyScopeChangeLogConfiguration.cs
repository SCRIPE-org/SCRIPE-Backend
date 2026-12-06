using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integrations.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ApiKeyScopeChangeLogConfiguration : IEntityTypeConfiguration<ApiKeyScopeChangeLog>
{
    public void Configure(EntityTypeBuilder<ApiKeyScopeChangeLog> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PreviousScopes).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.NewScopes).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.ChangedByUserId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ChangedByUserName).HasMaxLength(100);

        builder.HasIndex(x => x.TenantId).HasDatabaseName("IX_ak_scope_chg_tenant_id");
        builder.HasIndex(x => new { x.ApiKeyId, x.ChangedAt });

        builder
            .HasOne(x => x.ApiKey)
            .WithMany(x => x.ScopeChangeLogs)
            .HasForeignKey(x => x.ApiKeyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
