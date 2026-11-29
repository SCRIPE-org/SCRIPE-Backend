using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for QuotaCounter records.
/// </summary>
public class QuotaCounterConfiguration : IEntityTypeConfiguration<QuotaCounter>
{
    public void Configure(EntityTypeBuilder<QuotaCounter> builder)
    {
        builder.HasKey(q => q.Id);

        builder.Property(q => q.ResourceType).IsRequired().HasMaxLength(50);

        // One counter per tenant per resource type
        builder.HasIndex(q => new { q.TenantId, q.ResourceType }).IsUnique();
        builder.HasIndex(q => q.TenantId);
        builder.HasIndex(q => q.PoolRootTenantId);
        builder.HasIndex(q => q.IsDeleted);

        // Composite index for pool aggregation queries
        builder.HasIndex(q => new
        {
            q.PoolRootTenantId,
            q.ResourceType,
            q.IsDeleted,
        });
    }
}
