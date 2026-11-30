using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class TrainingGroupConfiguration : IEntityTypeConfiguration<TrainingGroup>
{
    public void Configure(EntityTypeBuilder<TrainingGroup> builder)
    {
        builder.ToTable("TrainingGroups");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(150);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(150);
        builder.Property(e => e.Code).HasMaxLength(50);
        builder.Property(e => e.ScheduleDescriptionEn).HasMaxLength(500);
        builder.Property(e => e.ScheduleDescriptionAr).HasMaxLength(500);
        builder.Property(e => e.ScheduleDaysOfWeek).HasMaxLength(50);
        builder.Property(e => e.ScheduleStartTime).HasMaxLength(10);
        builder.Property(e => e.ScheduleEndTime).HasMaxLength(10);
        builder.Property(e => e.ScheduleTimeZoneId).HasMaxLength(100);
        builder.Property(e => e.RowVersion).IsRowVersion();

        builder
            .HasOne(e => e.Offering)
            .WithMany()
            .HasForeignKey(e => e.OfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.TenantId, e.OfferingId });
        builder.HasIndex(e => new { e.TenantId, e.Status });
    }
}
