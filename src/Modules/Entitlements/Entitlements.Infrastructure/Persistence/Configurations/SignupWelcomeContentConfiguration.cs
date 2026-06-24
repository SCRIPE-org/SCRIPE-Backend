using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the SignupWelcomeContent entity.
/// </summary>
public class SignupWelcomeContentConfiguration : IEntityTypeConfiguration<SignupWelcomeContent>
{
    public void Configure(EntityTypeBuilder<SignupWelcomeContent> builder)
    {
        builder.ToTable("SignupWelcomeContents");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Key).IsRequired().HasMaxLength(100);
        builder.Property(c => c.HeadlineEn).IsRequired().HasMaxLength(200);
        builder.Property(c => c.HeadlineAr).IsRequired().HasMaxLength(200);
        builder.Property(c => c.SubcopyEn).IsRequired().HasMaxLength(500);
        builder.Property(c => c.SubcopyAr).IsRequired().HasMaxLength(500);
        builder.Property(c => c.CtaLabelEn).IsRequired().HasMaxLength(100);
        builder.Property(c => c.CtaLabelAr).IsRequired().HasMaxLength(100);
        builder.Property(c => c.TrustedByLabelEn).IsRequired().HasMaxLength(200);
        builder.Property(c => c.TrustedByLabelAr).IsRequired().HasMaxLength(200);

        builder.HasIndex(c => c.Key).IsUnique();
        builder.HasIndex(c => c.IsDeleted);
    }
}
