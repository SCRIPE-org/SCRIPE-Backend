using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for SignupTrustMark records.
/// </summary>
public class SignupTrustMarkConfiguration : IEntityTypeConfiguration<SignupTrustMark>
{
    public void Configure(EntityTypeBuilder<SignupTrustMark> builder)
    {
        builder.ToTable("SignupTrustMarks");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Key).IsRequired().HasMaxLength(100);
        builder.Property(m => m.LabelEn).IsRequired().HasMaxLength(200);
        builder.Property(m => m.LabelAr).IsRequired().HasMaxLength(200);
        builder.Property(m => m.IconKey).HasMaxLength(100);
        builder.Property(m => m.AssetUrl).HasMaxLength(500);
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(m => m.Key).IsUnique();
        builder.HasIndex(m => m.IsDeleted);
        builder.HasIndex(m => m.SortOrder);
    }
}
