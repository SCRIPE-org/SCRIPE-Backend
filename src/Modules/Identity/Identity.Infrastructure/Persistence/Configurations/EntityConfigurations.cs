using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

public class AdminConfiguration : IEntityTypeConfiguration<Admin>
{
    public void Configure(EntityTypeBuilder<Admin> builder)
    {
        builder.ToTable("Admins");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Username).IsRequired().HasMaxLength(100);
        builder.Property(a => a.PasswordHash).IsRequired().HasMaxLength(200);
        builder.Property(a => a.FirstName).HasMaxLength(100);
        builder.Property(a => a.LastName).HasMaxLength(100);
        builder.Property(a => a.Email).HasMaxLength(100);
        builder.Property(a => a.PhoneNumber).HasMaxLength(20);

        builder.HasIndex(a => a.Username).IsUnique();
        builder.HasIndex(a => a.Email);
        builder.HasIndex(a => a.IsDeleted);

        // Ignore domain events collection
        builder.Ignore(a => a.DomainEvents);

        builder.HasMany(a => a.AdminRoles)
            .WithOne(ar => ar.Admin)
            .HasForeignKey(ar => ar.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);

        builder.Property(u => u.Username).IsRequired().HasMaxLength(100);
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(200);
        builder.Property(u => u.Email).HasMaxLength(100);
        builder.Property(u => u.PhoneNumber).HasMaxLength(20);
        builder.Property(u => u.FirstName).HasMaxLength(100);
        builder.Property(u => u.LastName).HasMaxLength(100);
        builder.Property(u => u.NationalId).HasMaxLength(50);
        builder.Property(u => u.ImagePath).HasMaxLength(500);

        builder.HasIndex(u => u.Username).IsUnique();
        builder.HasIndex(u => u.Email);
        builder.HasIndex(u => u.PhoneNumber);
        builder.HasIndex(u => u.IsDeleted);

        builder.Ignore(u => u.DomainEvents);
    }
}

public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Resource).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Action).IsRequired().HasMaxLength(50);
        builder.Property(p => p.DefaultScope).HasMaxLength(50);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Category).HasMaxLength(100);

        builder.HasIndex(p => new { p.Resource, p.Action }).IsUnique();
        builder.HasIndex(p => p.Category);

        builder.Ignore(p => p.PermissionCode);
    }
}

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name).IsRequired().HasMaxLength(100);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.Property(r => r.Description).HasMaxLength(500);

        builder.HasIndex(r => r.Code).IsUnique();
        builder.HasIndex(r => r.SiteId);

        builder.HasOne(r => r.Site)
            .WithMany(s => s.Roles)
            .HasForeignKey(r => r.SiteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.RolePermissions)
            .WithOne(rp => rp.Role)
            .HasForeignKey(rp => rp.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(r => r.AdminRoles)
            .WithOne(ar => ar.Role)
            .HasForeignKey(ar => ar.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions");
        builder.HasKey(rp => rp.Id);

        builder.Property(rp => rp.ScopeOverride).HasMaxLength(50);
        builder.Property(rp => rp.RestrictedFieldsJson).HasMaxLength(2000);

        builder.HasIndex(rp => new { rp.RoleId, rp.PermissionId }).IsUnique();

        builder.HasOne(rp => rp.Permission)
            .WithMany(p => p.RolePermissions)
            .HasForeignKey(rp => rp.PermissionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class AdminRoleConfiguration : IEntityTypeConfiguration<AdminRole>
{
    public void Configure(EntityTypeBuilder<AdminRole> builder)
    {
        builder.ToTable("AdminRoles");
        builder.HasKey(ar => ar.Id);

        builder.HasIndex(ar => new { ar.AdminId, ar.RoleId, ar.SiteId }).IsUnique();
        builder.HasIndex(ar => ar.ExpiresAt);

        builder.HasOne(ar => ar.Site)
            .WithMany(s => s.AdminRoles)
            .HasForeignKey(ar => ar.SiteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.ToTable("Sites");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.Code).IsRequired().HasMaxLength(50);
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.Address).HasMaxLength(500);
        builder.Property(s => s.HierarchyPath).HasMaxLength(1000);

        builder.HasIndex(s => s.Code).IsUnique();
        builder.HasIndex(s => s.ParentSiteId);
        builder.HasIndex(s => s.HierarchyPath);

        builder.HasOne(s => s.ParentSite)
            .WithMany(s => s.ChildSites)
            .HasForeignKey(s => s.ParentSiteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(rt => rt.Id);

        builder.Property(rt => rt.Token).IsRequired().HasMaxLength(500);
        builder.Property(rt => rt.DeviceInfo).HasMaxLength(500);
        builder.Property(rt => rt.IpAddress).HasMaxLength(50);
        builder.Property(rt => rt.ReplacedByToken).HasMaxLength(500);
        builder.Property(rt => rt.RevokedReason).HasMaxLength(200);

        builder.HasIndex(rt => rt.Token);
        builder.HasIndex(rt => rt.UserId);
        builder.HasIndex(rt => rt.AdminId);
        builder.HasIndex(rt => rt.ExpiresAt);

        builder.HasOne(rt => rt.User)
            .WithMany()
            .HasForeignKey(rt => rt.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(rt => rt.Admin)
            .WithMany()
            .HasForeignKey(rt => rt.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class OtpCodeConfiguration : IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<OtpCode> builder)
    {
        builder.ToTable("OtpCodes");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Code).IsRequired().HasMaxLength(10);

        builder.HasIndex(o => o.UserId);
        builder.HasIndex(o => o.AdminId);
        builder.HasIndex(o => o.ExpiresAt);

        builder.HasOne(o => o.User)
            .WithMany()
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(o => o.Admin)
            .WithMany()
            .HasForeignKey(o => o.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
