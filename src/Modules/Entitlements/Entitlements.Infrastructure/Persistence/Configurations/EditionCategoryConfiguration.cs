
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the EditionCategory entity.
/// </summary>
public class EditionCategoryConfiguration : IEntityTypeConfiguration<EditionCategory>
{
    public void Configure(EntityTypeBuilder<EditionCategory> builder)
    {
        builder.ToTable("EditionCategories");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).IsRequired().HasMaxLength(100);
        builder.Property(c => c.DisplayNameEn).IsRequired().HasMaxLength(200);
        builder.Property(c => c.DisplayNameAr).HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.DescriptionAr).HasMaxLength(500);
        builder.Property(c => c.IconKey).HasMaxLength(50);

        builder.HasIndex(c => c.Name).IsUnique();
        builder.HasIndex(c => c.IsDeleted);
        builder.HasIndex(c => c.SortOrder);
    }
}
