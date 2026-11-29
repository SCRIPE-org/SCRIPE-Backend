using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class LeaveBalanceMovementConfiguration : IEntityTypeConfiguration<LeaveBalanceMovement>
{
    public void Configure(EntityTypeBuilder<LeaveBalanceMovement> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.LeaveBalanceId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });
        builder.HasIndex(e => new { e.TenantId, e.IdempotencyKey })
            .IsUnique()
            .HasFilter(null); // Will be indexed when not null

        builder.Property(e => e.AmountDays)
            .HasPrecision(5, 2);

        builder.Property(e => e.BalanceAfter)
            .HasPrecision(5, 2);

        builder.Property(e => e.Reason)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(e => e.IdempotencyKey)
            .HasMaxLength(100);
    }
}
