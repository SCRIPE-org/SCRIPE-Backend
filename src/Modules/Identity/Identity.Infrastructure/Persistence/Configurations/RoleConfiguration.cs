using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Role records.
/// </summary>
public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.HasKey(r => r.Id);

        builder.Property(r => r.NameEn).IsRequired().HasMaxLength(150);
        builder.Property(r => r.NameAr).IsRequired().HasMaxLength(150);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(150);
        builder.Property(r => r.DescriptionEn).HasMaxLength(500);
        builder.Property(r => r.DefaultLandingTarget).HasMaxLength(128).IsUnicode(false);
        builder.Property(r => r.IsLandingEnforced).HasDefaultValue(false).IsRequired();

        // Code must be unique per Tenant (or global if TenantId is null).
        // Note: SQL unique constraint treats multiple NULLs as unique in some DBs,
        // but explicit index on {Code, TenantId} is safer for logical scoping.
        // For Oracle compat, we rely on the composite index.
        builder.HasIndex(r => new { r.Code, r.TenantId }).IsUnique();
        builder.HasIndex(r => r.TenantId);
        builder.HasIndex(r => r.IsDeleted);
        builder.HasIndex(r => new { r.TenantId, r.IsDeleted });

        builder
            .HasOne(r => r.Tenant)
            .WithMany(t => t.Roles)
            .HasForeignKey(r => r.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(r => r.RolePermissions)
            .WithOne(rp => rp.Role)
            .HasForeignKey(rp => rp.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(r => r.AdminRoles)
            .WithOne(ar => ar.Role)
            .HasForeignKey(ar => ar.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
