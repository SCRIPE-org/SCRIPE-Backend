using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class StaffScheduleAssignmentConfiguration
    : IEntityTypeConfiguration<StaffScheduleAssignment>
{
    public void Configure(EntityTypeBuilder<StaffScheduleAssignment> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.EffectiveStartDate,
        });

        builder.Property(e => e.Notes).HasMaxLength(1000);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.WorkSchedule)
            .WithMany()
            .HasForeignKey(e => e.WorkScheduleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
