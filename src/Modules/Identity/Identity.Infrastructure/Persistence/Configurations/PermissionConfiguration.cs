using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Permission records.
/// </summary>
public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Resource).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Action).IsRequired().HasMaxLength(50);
        builder.Property(p => p.DefaultScope).HasMaxLength(50);
        builder.Property(p => p.DescriptionEn).HasMaxLength(500);
        builder.Property(p => p.DescriptionAr).HasMaxLength(500);
        builder.Property(p => p.Category).HasMaxLength(100);
        builder.Property(p => p.RequiredModule).HasMaxLength(100);
        builder.Property(p => p.RequiredFeature).HasMaxLength(200);

        builder.HasIndex(p => new { p.Resource, p.Action }).IsUnique();
        builder.HasIndex(p => p.Category);
        builder.HasIndex(p => p.RequiredModule);
        builder.HasIndex(p => p.RequiredFeature);

        builder.Ignore(p => p.PermissionCode);
    }
}