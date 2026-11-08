using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminCredential records in the identity schema.
/// </summary>
public class AdminCredentialConfiguration : IEntityTypeConfiguration<AdminCredential>
{
    public void Configure(EntityTypeBuilder<AdminCredential> builder)
    {
        builder.ToTable("admin_credentials", "identity");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Category).IsRequired().HasMaxLength(64);
        builder.Property(x => x.IssuingBody).IsRequired().HasMaxLength(100);
        builder.Property(x => x.CredentialTitle).IsRequired().HasMaxLength(200);
        builder.Property(x => x.CertificateNumber).IsRequired().HasMaxLength(100);
        builder.Property(x => x.VerificationStatus).IsRequired().HasMaxLength(32);
        builder.Property(x => x.AttachmentUrl).HasMaxLength(500);
        builder.Property(x => x.StadiumZonesJson).HasMaxLength(500);

        builder.HasIndex(x => x.AdminId);
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.AdminId, x.Category });

        builder
            .HasOne(x => x.Admin)
            .WithMany()
            .HasForeignKey(x => x.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
