using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for WebAuthnChallenge records.
/// </summary>
public class WebAuthnChallengeConfiguration : IEntityTypeConfiguration<WebAuthnChallenge>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<WebAuthnChallenge> builder)
    {
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Challenge).IsRequired().HasMaxLength(200);
        builder.Property(c => c.CeremonyType).IsRequired().HasMaxLength(20);
        builder.Property(c => c.Origin).HasMaxLength(300);
        builder.Property(c => c.RpId).HasMaxLength(253);
        builder.Property(c => c.ChallengeToken).HasMaxLength(128);
        builder.Property(c => c.OptionsJson).HasMaxLength(50000);

        // Index for lookups by admin + ceremony type
        builder.HasIndex(c => new { c.AdminId, c.CeremonyType });

        // Index for atomic challenge token / challenge lookups
        builder.HasIndex(c => c.ChallengeToken);
        builder.HasIndex(c => new { c.Challenge, c.CeremonyType });

        // Index for cleanup job (delete expired)
        builder.HasIndex(c => c.ExpiresAt);

        builder
            .HasOne(c => c.Admin)
            .WithMany()
            .HasForeignKey(c => c.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
