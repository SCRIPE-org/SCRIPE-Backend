using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class StaffPersonalRecordConfiguration : IEntityTypeConfiguration<StaffPersonalRecord>
{
    public void Configure(EntityTypeBuilder<StaffPersonalRecord> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.NationalId });

        builder.Property(e => e.Gender)
            .HasMaxLength(20);

        builder.Property(e => e.Nationality)
            .HasMaxLength(100);

        builder.Property(e => e.MaritalStatus)
            .HasMaxLength(30);

        builder.Property(e => e.NationalId)
            .HasMaxLength(50);

        builder.Property(e => e.SocialInsuranceNumber)
            .HasMaxLength(50);

        builder.Property(e => e.TaxId)
            .HasMaxLength(50);

        builder.Property(e => e.EmergencyContactName)
            .HasMaxLength(150);

        builder.Property(e => e.EmergencyContactRelationship)
            .HasMaxLength(50);

        builder.Property(e => e.EmergencyContactPhone)
            .HasMaxLength(50);

        builder.Property(e => e.BankName)
            .HasMaxLength(150);

        builder.Property(e => e.BankAccountNumber)
            .HasMaxLength(50);

        builder.Property(e => e.Iban)
            .HasMaxLength(50);

        builder.Property(e => e.SwiftCode)
            .HasMaxLength(30);

        builder.Property(e => e.MedicalRestrictions)
            .HasMaxLength(500);

        builder.Property(e => e.Notes)
            .HasMaxLength(1000);
    }
}
