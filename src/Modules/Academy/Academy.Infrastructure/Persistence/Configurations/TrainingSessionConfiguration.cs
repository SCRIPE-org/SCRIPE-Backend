using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class TrainingSessionConfiguration : IEntityTypeConfiguration<TrainingSession>
{
    public void Configure(EntityTypeBuilder<TrainingSession> builder)
    {
        builder.ToTable("TrainingSessions");
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.GroupNameEn).IsRequired().HasMaxLength(150);
        builder.Property(e => e.GroupNameAr).IsRequired().HasMaxLength(150);
        builder.Property(e => e.OfferingNameEn).IsRequired().HasMaxLength(150);
        builder.Property(e => e.OfferingNameAr).IsRequired().HasMaxLength(150);
        builder.Property(e => e.TimeZoneId).IsRequired().HasMaxLength(100);
        builder.Property(e => e.ObjectivesEn).HasMaxLength(1000);
        builder.Property(e => e.ObjectivesAr).HasMaxLength(1000);
        builder.Property(e => e.LocationNameEn).HasMaxLength(200);
        builder.Property(e => e.LocationNameAr).HasMaxLength(200);
        builder.Property(e => e.PartnerReservationReference).HasMaxLength(200);
        builder.Property(e => e.CancellationReason).HasMaxLength(500);
        // BaseDbContext advances the portable token. Every provider compares the original bytes on UPDATE.
        builder
            .Property(e => e.RowVersion)
            .IsRequired()
            .HasMaxLength(16)
            .IsConcurrencyToken()
            .ValueGeneratedNever();
        builder.HasIndex(e => new { e.TenantId, e.StartUtc });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.BranchId,
            e.StartUtc,
        });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.GroupId,
            e.StartUtc,
        });
    }
}

public sealed class TrainingSessionCoachConfiguration
    : IEntityTypeConfiguration<TrainingSessionCoach>
{
    public void Configure(EntityTypeBuilder<TrainingSessionCoach> builder)
    {
        builder.ToTable("TrainingSessionCoaches");
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.FullName).IsRequired().HasMaxLength(300);
        builder
            .HasOne<TrainingSession>()
            .WithMany()
            .HasForeignKey(e => e.SessionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.SessionId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.SessionId,
        });
    }
}

public sealed class TrainingSessionSchedulingFenceConfiguration
    : IEntityTypeConfiguration<TrainingSessionSchedulingFence>
{
    public void Configure(EntityTypeBuilder<TrainingSessionSchedulingFence> builder)
    {
        builder.ToTable("TrainingSessionSchedulingFences");
        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.Revision).IsConcurrencyToken().ValueGeneratedNever();
    }
}
