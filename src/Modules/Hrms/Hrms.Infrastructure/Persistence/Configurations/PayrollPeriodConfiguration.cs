using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class PayrollPeriodConfiguration : IEntityTypeConfiguration<PayrollPeriod>
{
    public void Configure(EntityTypeBuilder<PayrollPeriod> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.Year,
                e.Month,
            })
            .IsUnique();

        builder.Property(e => e.Year).IsRequired();

        builder.Property(e => e.Month).IsRequired();

        builder.Property(e => e.StartDate).IsRequired();

        builder.Property(e => e.EndDate).IsRequired();

        builder.Property(e => e.Name).IsRequired().HasMaxLength(100);

        builder.Property(e => e.Status).IsRequired();

        builder
            .HasMany(e => e.PayrollRuns)
            .WithOne(r => r.PayrollPeriod)
            .HasForeignKey(r => r.PayrollPeriodId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
