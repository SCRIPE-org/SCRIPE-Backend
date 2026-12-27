using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class AcademyAthleteConfiguration : IEntityTypeConfiguration<AcademyAthlete>
{
    public void Configure(EntityTypeBuilder<AcademyAthlete> builder)
    {
        builder.ToTable("Athletes");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.MembershipNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.PhoneNumber).HasMaxLength(50);
        builder.Property(e => e.QrCodeToken).HasMaxLength(64);

        builder.Property(e => e.FirstNameEn).IsRequired().HasMaxLength(100);
        builder.Property(e => e.LastNameEn).IsRequired().HasMaxLength(100);
        builder.Property(e => e.FirstNameAr).IsRequired().HasMaxLength(100);
        builder.Property(e => e.LastNameAr).IsRequired().HasMaxLength(100);

        builder.Property(e => e.NationalId).HasMaxLength(50);
        builder.Property(e => e.Gender).HasMaxLength(20);
        builder.Property(e => e.GuardianName).HasMaxLength(200);
        builder.Property(e => e.GuardianPhone).HasMaxLength(50);
        builder.Property(e => e.GuardianRelationship).HasMaxLength(50);
        builder.Property(e => e.EmergencyContactName).HasMaxLength(200);
        builder.Property(e => e.EmergencyContactPhone).HasMaxLength(50);
        builder.Property(e => e.Status).HasMaxLength(30);

        builder.HasIndex(e => new { e.TenantId, e.MembershipNumber }).IsUnique();
        builder.HasIndex(e => e.QrCodeToken).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.ContactId }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.PrimaryBranchId });
        builder.HasIndex(e => new { e.TenantId, e.AthleteProfileId });
    }
}
