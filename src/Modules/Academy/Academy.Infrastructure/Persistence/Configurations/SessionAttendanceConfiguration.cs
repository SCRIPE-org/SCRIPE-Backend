using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class SessionAttendanceConfiguration : IEntityTypeConfiguration<SessionAttendance>
{
    public void Configure(EntityTypeBuilder<SessionAttendance> builder)
    {
        builder.ToTable("SessionAttendance");
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.Reason).HasMaxLength(500);
        builder.Property(e => e.RowVersion).IsConcurrencyToken().ValueGeneratedNever();
        builder.HasOne<TrainingSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.SessionId, e.AthleteId }).IsUnique();
    }
}

public sealed class AttendanceBulkReceiptConfiguration : IEntityTypeConfiguration<AttendanceBulkReceipt>
{
    public void Configure(EntityTypeBuilder<AttendanceBulkReceipt> builder)
    {
        builder.ToTable("AttendanceBulkReceipts");
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.Fingerprint).IsRequired().HasMaxLength(64);
        builder.Property(e => e.ResponseJson).IsRequired();
        builder.HasOne<TrainingSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.SessionId, e.ActorId, e.IdempotencyKey }).IsUnique();
    }
}

public sealed class AttendanceCorrectionConfiguration : IEntityTypeConfiguration<AttendanceCorrection>
{
    public void Configure(EntityTypeBuilder<AttendanceCorrection> builder)
    {
        builder.ToTable("AttendanceCorrections");
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.Reason).IsRequired().HasMaxLength(500);
        builder.Property(e => e.BeforeJson).IsRequired();
        builder.Property(e => e.AfterJson).IsRequired();
        builder.HasOne<TrainingSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.SessionId, e.AthleteId, e.ChangedAtUtc });
    }
}
