using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.Status,
        });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.StartDate,
            e.EndDate,
        });

        builder.Property(e => e.TotalDays).HasPrecision(5, 2);

        builder.Property(e => e.Reason).IsRequired().HasMaxLength(1000);

        builder.Property(e => e.AttachmentMediaId).HasMaxLength(256);

        builder.Property(e => e.AttachmentFileName).HasMaxLength(256);

        builder.Property(e => e.DecisionByUserId).HasMaxLength(128);

        builder.Property(e => e.DecisionReason).HasMaxLength(1000);

        builder.Property(e => e.CancellationReason).HasMaxLength(1000);

        builder.Property(e => e.CancelledByUserId).HasMaxLength(128);
    }
}
