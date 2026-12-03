using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.StaffMemberId,
                e.Date,
            })
            .IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.Date });

        builder.Property(e => e.TotalWorkedHours).HasPrecision(5, 2);

        builder.Property(e => e.Timezone).IsRequired().HasMaxLength(50);

        builder.Property(e => e.ExternalRowKey).HasMaxLength(150);

        builder.Property(e => e.Notes).HasMaxLength(1000);

        builder.Property(e => e.OvertimeApprovalNotes).HasMaxLength(500);

        builder.Property(e => e.ConfirmedAbsenceReason).HasMaxLength(500);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.WorkSchedule)
            .WithMany()
            .HasForeignKey(e => e.WorkScheduleId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.ShiftTemplate)
            .WithMany()
            .HasForeignKey(e => e.ShiftTemplateId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.LeaveRequest)
            .WithMany()
            .HasForeignKey(e => e.LeaveRequestId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
