using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the TenantPermission entity.
/// </summary>
public class TenantPermissionConfiguration : IEntityTypeConfiguration<TenantPermission>
{
    public void Configure(EntityTypeBuilder<TenantPermission> builder)
    {
        builder.ToTable("TenantPermissions");
        builder.HasKey(tp => tp.Id);

        builder.HasIndex(tp => new { tp.TenantId, tp.PermissionId }).IsUnique();
        builder.HasIndex(tp => tp.TenantId);
        builder.HasIndex(tp => tp.PermissionId);

        builder
            .HasOne(tp => tp.Tenant)
            .WithMany(t => t.TenantPermissions)
            .HasForeignKey(tp => tp.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(tp => tp.Permission)
            .WithMany(p => p.TenantPermissions)
            .HasForeignKey(tp => tp.PermissionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}