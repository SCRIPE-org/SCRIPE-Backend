using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for PersonalAccessToken records.
/// </summary>
public class PersonalAccessTokenConfiguration : IEntityTypeConfiguration<PersonalAccessToken>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PersonalAccessToken> builder)
    {
        builder.ToTable("personal_access_tokens", "identity");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.TokenHash).IsRequired().HasMaxLength(128);
        builder.Property(p => p.TokenPrefix).IsRequired().HasMaxLength(32);
        builder.Property(p => p.ScopesJson).HasMaxLength(2000);
        builder.Property(p => p.AllowedCidrsJson).HasMaxLength(2048);
        builder.Property(p => p.RevokedReason).HasMaxLength(250);
        builder.Property(p => p.LastUsedIp).HasMaxLength(50);
        builder.Property(p => p.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasIndex(p => p.TokenHash).IsUnique();
        builder.HasIndex(p => p.AdminId);
        builder.HasIndex(p => p.TenantId);

        builder
            .HasOne(p => p.Admin)
            .WithMany()
            .HasForeignKey(p => p.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
