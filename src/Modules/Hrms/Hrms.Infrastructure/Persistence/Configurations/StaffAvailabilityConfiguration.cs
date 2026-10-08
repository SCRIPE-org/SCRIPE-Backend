using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Hrms.Domain.Entities;

namespace Hrms.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class StaffAvailabilityConfiguration : IEntityTypeConfiguration<StaffAvailability>
{
    public void Configure(EntityTypeBuilder<StaffAvailability> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.StaffMemberId)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(e => e.DayOfWeek)
            .IsRequired();
        builder.Property(e => e.StartTime)
            .IsRequired()
            .HasMaxLength(10);
        builder.Property(e => e.EndTime)
            .IsRequired()
            .HasMaxLength(10);

    }
}
