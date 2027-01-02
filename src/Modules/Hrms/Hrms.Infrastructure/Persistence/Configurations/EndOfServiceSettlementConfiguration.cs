using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public sealed class EndOfServiceSettlementConfiguration
    : IEntityTypeConfiguration<EndOfServiceSettlement>
{
    public void Configure(EntityTypeBuilder<EndOfServiceSettlement> builder)
    {
        builder.ToTable("end_of_service_settlements");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.SettlementNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.SettlementNumber).IsRequired().HasMaxLength(40);
        builder.Property(e => e.ServiceYears).HasPrecision(8, 2);
        builder.Property(e => e.LastMonthlySalary).HasPrecision(18, 2);
        builder.Property(e => e.GratuityAmount).HasPrecision(18, 2);
        builder.Property(e => e.UnusedLeaveDays).HasPrecision(8, 2);
        builder.Property(e => e.LeaveEncashmentAmount).HasPrecision(18, 2);
        builder.Property(e => e.UnpaidWagesAmount).HasPrecision(18, 2);
        builder.Property(e => e.OutstandingAdvanceDeduction).HasPrecision(18, 2);
        builder.Property(e => e.UnappliedPenaltyDeduction).HasPrecision(18, 2);
        builder.Property(e => e.OtherAdjustments).HasPrecision(18, 2);
        builder.Property(e => e.NetSettlementAmount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.ClearanceOverrideReason).HasMaxLength(500);
        builder.Property(e => e.ApprovedBy).HasMaxLength(150);
        builder.Property(e => e.CalculationNotes).HasMaxLength(1000);
        builder.Property(e => e.LegalDisclaimer).HasMaxLength(1000);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
