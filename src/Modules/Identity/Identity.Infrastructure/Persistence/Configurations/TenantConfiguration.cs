using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the Tenant entity.
/// </summary>
public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(100);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.Address).HasMaxLength(500);
        builder.Property(t => t.HierarchyPath).HasMaxLength(1000);

        builder.HasIndex(t => t.Code).IsUnique();
        builder.HasIndex(t => t.ParentTenantId);
        builder.HasIndex(t => t.HierarchyPath);
        builder.HasIndex(t => t.IsDeleted);
        builder.HasIndex(t => new { t.IsDeleted, t.HierarchyPath });
        builder.HasIndex(t => new { t.IsDeleted, t.ParentTenantId });

        builder
            .HasOne(t => t.ParentTenant)
            .WithMany(t => t.ChildTenants)
            .HasForeignKey(t => t.ParentTenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}