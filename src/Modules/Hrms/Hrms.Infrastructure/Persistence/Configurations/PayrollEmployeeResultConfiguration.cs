using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class PayrollEmployeeResultConfiguration : IEntityTypeConfiguration<PayrollEmployeeResult>
{
    public void Configure(EntityTypeBuilder<PayrollEmployeeResult> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.PayrollRunId);
        builder.HasIndex(e => e.StaffMemberId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.PayrollRunId,
                e.StaffMemberId,
            })
            .IsUnique();

        builder.Property(e => e.WageBasis).IsRequired();

        builder.Property(e => e.BaseRate).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.BaseEarnings).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.RecurringAllowances).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.OneOffEarnings).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.ApprovedOvertimeEarnings).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.RecordedDeductions).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.GrossEarnings).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.EmployeeStatutoryWithholdings).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.EmployerStatutoryContributions).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.InsurableWage).HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(e => e.AnnualTaxableIncome).HasPrecision(18, 2).HasDefaultValue(0m);
        builder
            .Property(e => e.EmployeeSocialInsuranceAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);
        builder
            .Property(e => e.EmployerSocialInsuranceAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);
        builder
            .Property(e => e.IncomeTaxWithholdingAmount)
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);
        builder.Property(e => e.MartyrsFundAmount).HasPrecision(18, 2).HasDefaultValue(0m);

        builder.Property(e => e.NetPayable).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.ReviewReason).HasMaxLength(500);

        builder
            .HasOne(e => e.PayrollRun)
            .WithMany(r => r.EmployeeResults)
            .HasForeignKey(e => e.PayrollRunId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(e => e.LineItems)
            .WithOne(l => l.PayrollEmployeeResult)
            .HasForeignKey(l => l.PayrollEmployeeResultId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
