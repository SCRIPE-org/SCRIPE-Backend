using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for AdminPasskey records.
/// </summary>
public class AdminPasskeyConfiguration : IEntityTypeConfiguration<AdminPasskey>
{
    public void Configure(EntityTypeBuilder<AdminPasskey> builder)
    {
        builder.ToTable("AdminPasskeys");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.CredentialId).IsRequired().HasMaxLength(1024);
        builder.Property(p => p.PublicKey).IsRequired().HasMaxLength(2048);
        builder.Property(p => p.DeviceName).IsRequired().HasMaxLength(100);
        builder.Property(p => p.AttestationType).HasMaxLength(20);
        builder.Property(p => p.Transports).HasMaxLength(100);
        builder.Property(p => p.Aaguid).HasMaxLength(36);

        // Unique constraint on credential ID (globally unique per WebAuthn spec)
        builder.HasIndex(p => p.CredentialId).IsUnique();

        // Index for admin lookups (list passkeys, exclude during registration)
        builder.HasIndex(p => p.AdminId);

        builder
            .HasOne(p => p.Admin)
            .WithMany()
            .HasForeignKey(p => p.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
