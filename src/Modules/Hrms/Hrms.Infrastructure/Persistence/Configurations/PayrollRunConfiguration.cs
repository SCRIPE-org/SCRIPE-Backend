using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class PayrollRunConfiguration : IEntityTypeConfiguration<PayrollRun>
{
    public void Configure(EntityTypeBuilder<PayrollRun> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.PayrollPeriodId);
        builder.HasIndex(e => new { e.TenantId, e.RunNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.RunNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.RunDate)
            .IsRequired();

        builder.Property(e => e.Status)
            .IsRequired();

        builder.Property(e => e.TotalGrossEarnings)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(e => e.TotalNetPayable)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(e => e.Notes)
            .HasMaxLength(500);

        builder.Property(e => e.FinalizedBy)
            .HasMaxLength(200);

        builder.Property(e => e.PaymentReference)
            .HasMaxLength(100);

        builder.Property(e => e.PaymentMethod)
            .HasMaxLength(50);

        builder.Property(e => e.PaymentReportedBy)
            .HasMaxLength(200);

        builder.Property(e => e.PaymentStatus)
            .IsRequired();

        builder.HasOne(e => e.PayrollPeriod)
            .WithMany(p => p.PayrollRuns)
            .HasForeignKey(e => e.PayrollPeriodId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.EmployeeResults)
            .WithOne(r => r.PayrollRun)
            .HasForeignKey(r => r.PayrollRunId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

