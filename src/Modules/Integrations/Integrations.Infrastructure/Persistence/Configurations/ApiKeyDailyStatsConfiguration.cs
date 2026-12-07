using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integrations.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ApiKeyDailyStatsConfiguration : IEntityTypeConfiguration<ApiKeyDailyStats>
{
    public void Configure(EntityTypeBuilder<ApiKeyDailyStats> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.AvgResponseTimeMs).HasPrecision(10, 2);

        // Index for direct RLS tenant filtering
        builder.HasIndex(x => x.TenantId).HasDatabaseName("IX_ak_daily_stats_tenant_id");
        // Unique constraint: one record per key per day
        builder.HasIndex(x => new { x.ApiKeyId, x.Date }).IsUnique();
        // Index for cleanup job
        builder.HasIndex(x => x.Date);

        builder
            .HasOne(x => x.ApiKey)
            .WithMany(x => x.DailyStats)
            .HasForeignKey(x => x.ApiKeyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
