using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

public sealed class QuotaReservationLeaseConfiguration
    : IEntityTypeConfiguration<QuotaReservationLease>
{
    public void Configure(EntityTypeBuilder<QuotaReservationLease> builder)
    {
        builder.ToTable("quota_reservation_leases");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ResourceType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.CorrelationKey).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Status).IsRequired().HasMaxLength(32);

        builder.HasIndex(x => new { x.Status, x.ExpiresAtUtc });
        builder.HasIndex(x => new { x.TenantId, x.CorrelationKey });
    }
}
