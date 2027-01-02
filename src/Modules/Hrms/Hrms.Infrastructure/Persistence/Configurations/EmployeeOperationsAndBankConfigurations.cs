using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public sealed class EmployeeAdvanceConfiguration : IEntityTypeConfiguration<EmployeeAdvance>
{
    public void Configure(EntityTypeBuilder<EmployeeAdvance> builder)
    {
        builder.ToTable("employee_advances");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.AdvanceNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.AdvanceNumber).IsRequired().HasMaxLength(40);
        builder.Property(e => e.PrincipalAmount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.InstallmentAmount).HasPrecision(18, 2);
        builder.Property(e => e.RepaidAmount).HasPrecision(18, 2);
        builder.Property(e => e.RemainingBalance).HasPrecision(18, 2);
        builder.Property(e => e.Reason).HasMaxLength(500);
        builder.Property(e => e.ApprovedBy).HasMaxLength(150);
        builder.Property(e => e.RejectionReason).HasMaxLength(500);
        builder.Property(e => e.DisbursementReference).HasMaxLength(120);
        builder.Property(e => e.DisbursementMethod).HasMaxLength(60);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(e => e.Repayments)
            .WithOne(r => r.Advance)
            .HasForeignKey(r => r.EmployeeAdvanceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class EmployeeAdvanceRepaymentConfiguration
    : IEntityTypeConfiguration<EmployeeAdvanceRepayment>
{
    public void Configure(EntityTypeBuilder<EmployeeAdvanceRepayment> builder)
    {
        builder.ToTable("employee_advance_repayments");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.EmployeeAdvanceId,
                e.InstallmentNumber,
            })
            .IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.DueYear, e.DueMonth, e.Status });

        builder.Property(e => e.ScheduledAmount).HasPrecision(18, 2);
        builder.Property(e => e.PaidAmount).HasPrecision(18, 2);
        builder.Property(e => e.Reference).HasMaxLength(120);

        builder
            .HasOne(e => e.PayrollRun)
            .WithMany()
            .HasForeignKey(e => e.PayrollRunId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class EmployeePenaltyConfiguration : IEntityTypeConfiguration<EmployeePenalty>
{
    public void Configure(EntityTypeBuilder<EmployeePenalty> builder)
    {
        builder.ToTable("employee_penalties");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.PenaltyNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });
        builder.HasIndex(e => new { e.TenantId, e.ApplyYear, e.ApplyMonth, e.Status });

        builder.Property(e => e.PenaltyNumber).IsRequired().HasMaxLength(40);
        builder.Property(e => e.DaysDeducted).HasPrecision(6, 2);
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.Reason).IsRequired().HasMaxLength(500);
        builder.Property(e => e.PolicyReference).HasMaxLength(120);
        builder.Property(e => e.ApprovedBy).HasMaxLength(150);
        builder.Property(e => e.RejectionReason).HasMaxLength(500);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.PayrollRun)
            .WithMany()
            .HasForeignKey(e => e.PayrollRunId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class EmployeeCustodyConfiguration : IEntityTypeConfiguration<EmployeeCustody>
{
    public void Configure(EntityTypeBuilder<EmployeeCustody> builder)
    {
        builder.ToTable("employee_custody");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.CustodyNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.CustodyNumber).IsRequired().HasMaxLength(40);
        builder.Property(e => e.AssetCategory).IsRequired().HasMaxLength(100);
        builder.Property(e => e.AssetName).IsRequired().HasMaxLength(200);
        builder.Property(e => e.AssetCode).IsRequired().HasMaxLength(60);
        builder.Property(e => e.SerialNumber).HasMaxLength(120);
        builder.Property(e => e.EstimatedValue).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.ConditionAtIssue).HasMaxLength(250);
        builder.Property(e => e.ConditionAtReturn).HasMaxLength(250);
        builder.Property(e => e.ReturnNotes).HasMaxLength(500);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.Project)
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.ConstructionSite)
            .WithMany()
            .HasForeignKey(e => e.ConstructionSiteId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class PayrollBankPaymentBatchConfiguration
    : IEntityTypeConfiguration<PayrollBankPaymentBatch>
{
    public void Configure(EntityTypeBuilder<PayrollBankPaymentBatch> builder)
    {
        builder.ToTable("payroll_bank_payment_batches");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.BatchNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.PayrollRunId });

        builder.Property(e => e.BatchNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.TotalNetAmount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.GeneratedBy).HasMaxLength(150);
        builder.Property(e => e.VoidReason).HasMaxLength(500);

        builder
            .HasOne(e => e.PayrollRun)
            .WithMany()
            .HasForeignKey(e => e.PayrollRunId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.PayrollPeriod)
            .WithMany()
            .HasForeignKey(e => e.PayrollPeriodId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(e => e.Items)
            .WithOne(i => i.Batch)
            .HasForeignKey(i => i.BatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PayrollBankPaymentItemConfiguration
    : IEntityTypeConfiguration<PayrollBankPaymentItem>
{
    public void Configure(EntityTypeBuilder<PayrollBankPaymentItem> builder)
    {
        builder.ToTable("payroll_bank_payment_items");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.BatchId });

        builder.Property(e => e.EmployeeCode).IsRequired().HasMaxLength(50);
        builder.Property(e => e.EmployeeName).IsRequired().HasMaxLength(250);
        builder.Property(e => e.BankName).HasMaxLength(150);
        builder.Property(e => e.BankBranchCode).HasMaxLength(30);
        builder.Property(e => e.MaskedAccountNumber).HasMaxLength(60);
        builder.Property(e => e.MaskedIban).HasMaxLength(60);
        builder.Property(e => e.AccountHolderName).HasMaxLength(200);
        builder.Property(e => e.NetPayableAmount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.ValidationMessage).HasMaxLength(300);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
