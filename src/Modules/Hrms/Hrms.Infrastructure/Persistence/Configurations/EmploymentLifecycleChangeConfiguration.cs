using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class EmploymentLifecycleChangeConfiguration : IEntityTypeConfiguration<EmploymentLifecycleChange>
{
    public void Configure(EntityTypeBuilder<EmploymentLifecycleChange> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.StaffMemberId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId, e.EffectiveDate });

        builder.Property(e => e.ChangeType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.Reason)
            .HasMaxLength(200);

        builder.Property(e => e.Notes)
            .HasMaxLength(1000);

        builder.Property(e => e.PreviousSummary)
            .HasMaxLength(2000);

        builder.Property(e => e.NewSummary)
            .HasMaxLength(2000);
    }
}
