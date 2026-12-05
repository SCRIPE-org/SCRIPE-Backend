using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class WorkScheduleDayConfiguration : IEntityTypeConfiguration<WorkScheduleDay>
{
    public void Configure(EntityTypeBuilder<WorkScheduleDay> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.WorkScheduleId);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.WorkScheduleId,
            e.DayOfWeek,
        });

        builder.Property(e => e.ExpectedHours).HasPrecision(5, 2);
    }
}
