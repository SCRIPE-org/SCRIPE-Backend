using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class EmploymentContractConfiguration : IEntityTypeConfiguration<EmploymentContract>
{
    public void Configure(EntityTypeBuilder<EmploymentContract> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.StaffMemberId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId, e.IsActive });
        builder.HasIndex(e => new { e.TenantId, e.ContractNumber }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.EndDate });

        builder.Property(e => e.ContractNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.ContractType)
            .IsRequired();

        builder.Property(e => e.Status)
            .IsRequired();

        builder.Property(e => e.JobTitle)
            .HasMaxLength(150);

        builder.Property(e => e.LegalEmployerName)
            .HasMaxLength(200);

        builder.Property(e => e.WorkingHoursPerWeek)
            .HasPrecision(5, 2);

        builder.Property(e => e.BaseSalary)
            .HasPrecision(18, 2);

        builder.Property(e => e.Currency)
            .HasMaxLength(10);

        builder.Property(e => e.DocumentFileName)
            .HasMaxLength(260);

        builder.Property(e => e.AmendmentReason)
            .HasMaxLength(500);

        builder.Property(e => e.Notes)
            .HasMaxLength(2000);
    }
}
