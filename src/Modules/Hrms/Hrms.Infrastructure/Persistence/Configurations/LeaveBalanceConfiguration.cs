using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId, e.LeaveYear }).IsUnique();

        builder.Property(e => e.EntitledDays)
            .HasPrecision(5, 2);

        builder.Property(e => e.OpeningBalanceDays)
            .HasPrecision(5, 2);

        builder.Property(e => e.CarriedOverDays)
            .HasPrecision(5, 2);

        builder.Property(e => e.AdjustedDays)
            .HasPrecision(5, 2);

        builder.Property(e => e.UsedDays)
            .HasPrecision(5, 2);

        builder.Property(e => e.CompanyPolicyDaysOverride)
            .HasPrecision(5, 2);

        builder.Property(e => e.EntitlementRuleApplied)
            .HasMaxLength(200);

        builder.Property(e => e.ReviewReason)
            .HasMaxLength(500);

        builder.Property(e => e.Notes)
            .HasMaxLength(1000);
    }
}
