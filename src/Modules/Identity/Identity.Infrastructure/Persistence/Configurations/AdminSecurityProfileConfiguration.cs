using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminSecurityProfile records in the identity schema.
/// </summary>
public class AdminSecurityProfileConfiguration : IEntityTypeConfiguration<AdminSecurityProfile>
{
    public void Configure(EntityTypeBuilder<AdminSecurityProfile> builder)
    {
        builder.ToTable("admin_security_profiles", "identity");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DuressPinHash).HasMaxLength(128);
        builder.Property(x => x.AllowedCidrsJson).HasMaxLength(2000);
        builder.Property(x => x.SigningKeyPublicPem).HasMaxLength(4000);
        builder.Property(x => x.SigningPinHash).HasMaxLength(128);
        builder.Property(x => x.DigitalSealSvg).HasMaxLength(8000);
        builder.Property(x => x.EncryptedVaultCiphertext).HasMaxLength(8000);
        builder.Property(x => x.CalDavFeedTokenHash).HasMaxLength(128);
        builder.Property(x => x.SupportVerificationPin).HasMaxLength(16);

        builder.HasIndex(x => x.AdminId).IsUnique();
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.Admin)
            .WithOne()
            .HasForeignKey<AdminSecurityProfile>(x => x.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
