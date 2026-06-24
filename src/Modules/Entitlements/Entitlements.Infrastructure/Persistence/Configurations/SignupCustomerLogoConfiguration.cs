using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for SignupCustomerLogo records.
/// </summary>
public class SignupCustomerLogoConfiguration : IEntityTypeConfiguration<SignupCustomerLogo>
{
    public void Configure(EntityTypeBuilder<SignupCustomerLogo> builder)
    {
        builder.ToTable("SignupCustomerLogos");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Key).IsRequired().HasMaxLength(100);
        builder.Property(l => l.Name).IsRequired().HasMaxLength(200);
        builder.Property(l => l.AssetUrl).IsRequired().HasMaxLength(500);

        builder.HasIndex(l => l.Key).IsUnique();
        builder.HasIndex(l => l.IsDeleted);
        builder.HasIndex(l => l.SortOrder);
    }
}
