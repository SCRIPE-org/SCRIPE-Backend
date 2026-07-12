using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Hrms.Domain.Entities;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class StaffAvailabilityConfiguration : IEntityTypeConfiguration<StaffAvailability>
{
    public void Configure(EntityTypeBuilder<StaffAvailability> builder)
    {
        builder.ToTable("StaffAvailabilities");
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.StaffMemberId)
            .IsRequired();
        builder.Property(e => e.DayOfWeek)
            .IsRequired();
        builder.Property(e => e.StartTime)
            .IsRequired();
        builder.Property(e => e.EndTime)
            .IsRequired();
        
            }
}
