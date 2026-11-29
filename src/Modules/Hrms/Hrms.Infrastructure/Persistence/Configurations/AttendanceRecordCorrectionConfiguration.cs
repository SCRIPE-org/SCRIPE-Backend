using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class AttendanceRecordCorrectionConfiguration : IEntityTypeConfiguration<AttendanceRecordCorrection>
{
    public void Configure(EntityTypeBuilder<AttendanceRecordCorrection> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.AttendanceRecordId);

        builder.Property(e => e.Reason)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(e => e.CorrectedByUserName)
            .HasMaxLength(150);

        builder.Property(e => e.PreviousWorkedHours)
            .HasPrecision(5, 2);

        builder.Property(e => e.NewWorkedHours)
            .HasPrecision(5, 2);

        builder.HasOne(e => e.AttendanceRecord)
            .WithMany(a => a.Corrections)
            .HasForeignKey(e => e.AttendanceRecordId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
