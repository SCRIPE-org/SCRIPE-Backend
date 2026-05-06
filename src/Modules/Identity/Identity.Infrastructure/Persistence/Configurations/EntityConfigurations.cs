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
        builder.Property(a => a.PhoneNumber).HasMaxLength(20);
        builder.Property(a => a.Email).IsRequired().HasMaxLength(200);

        // Account setup token fields
        builder.Property(a => a.AccountSetupTokenHash).HasMaxLength(200);
        builder.Property(a => a.IsAccountActivated).HasDefaultValue(false);

        // 2FA Fields
        builder.Property(a => a.TwoFactorSecret).HasMaxLength(100);
        builder.Property(a => a.IsTwoFactorEnabled).HasDefaultValue(false);
        builder.Property(a => a.BackupCodesJson).HasMaxLength(2000);
        builder.Property(a => a.LastTwoFactorCodeUsed).HasMaxLength(100);

        builder.HasIndex(a => a.Username).IsUnique();
        // Email unique per tenant (composite index) — allows same email across tenants
        builder.HasIndex(a => new { a.TenantId, a.Email }).IsUnique();
        // Standalone email index for login-by-email lookups (composite {TenantId,Email} 
        // can't be used when TenantId is not in the WHERE clause)
        builder.HasIndex(a => a.Email);
        builder.HasIndex(a => a.IsDeleted);
        builder.HasIndex(a => a.TenantId);
        builder.HasIndex(a => a.IsActive);
        builder.HasIndex(a => new
        {
            a.TenantId,
            a.IsActive,
            a.IsDeleted,
        });
        // Index for token lookup during account activation
        builder.HasIndex(a => a.AccountSetupTokenHash);

        // Ignore domain events collection
        builder.Ignore(a => a.DomainEvents);

        builder
            .HasMany(a => a.AdminRoles)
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

        builder
            .HasOne(u => u.Tenant)
            .WithMany()
            .HasForeignKey(u => u.TenantId)
            .IsRequired(true)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(u => u.Email).HasMaxLength(100);
        builder.Property(u => u.PhoneNumber).HasMaxLength(20);
        builder.Property(u => u.FirstName).HasMaxLength(100);
        builder.Property(u => u.LastName).HasMaxLength(100);
        builder.Property(u => u.NationalId).HasMaxLength(50);
        builder.Property(u => u.ImagePath).HasMaxLength(500);

        // 2FA Fields
        builder.Property(u => u.TwoFactorSecret).HasMaxLength(100);
        builder.Property(u => u.IsTwoFactorEnabled).HasDefaultValue(false);
        builder.Property(u => u.BackupCodesJson).HasMaxLength(2000);
        builder.Property(u => u.LastTwoFactorCodeUsed).HasMaxLength(100);

        builder.HasIndex(u => u.Username).IsUnique();
        builder.HasIndex(u => u.Email).IsUnique(); // Enforce unique email
        builder.HasIndex(u => u.PhoneNumber);
        builder.HasIndex(u => u.IsDeleted);
        builder.HasIndex(u => u.TenantId);
        builder.HasIndex(u => new
        {
            u.TenantId,
            u.IsActive,
            u.IsDeleted,
        });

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

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.NameEn).IsRequired().HasMaxLength(100);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.Property(r => r.DescriptionEn).HasMaxLength(500);

        // Code must be unique per Tenant (or global if TenantId is null)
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

public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions");
        builder.HasKey(rp => rp.Id);

        builder.Property(rp => rp.ScopeOverride).HasMaxLength(50);
        builder.Property(rp => rp.RestrictedFieldsJson).HasMaxLength(2000);

        builder.HasIndex(rp => new { rp.RoleId, rp.PermissionId }).IsUnique();
        builder.HasIndex(rp => rp.PermissionId);
        builder.HasIndex(rp => rp.IsDeleted);

        builder
            .HasOne(rp => rp.Permission)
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

        builder
            .HasIndex(ar => new
            {
                ar.AdminId,
                ar.RoleId,
                ar.TenantId,
            })
            .IsUnique();
        builder.HasIndex(ar => ar.ExpiresAt);
        builder.HasIndex(ar => ar.AdminId);
        builder.HasIndex(ar => ar.RoleId);
        builder.HasIndex(ar => ar.TenantId);
        builder.HasIndex(ar => ar.IsDeleted);

        builder
            .HasOne(ar => ar.Tenant)
            .WithMany(t => t.AdminRoles)
            .HasForeignKey(ar => ar.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

// ═══════════════════════════════════════════════════════════════
// Workspace Configuration
// ═══════════════════════════════════════════════════════════════

public class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.ToTable("Workspaces");
        builder.HasKey(w => w.Id);

        builder.Property(w => w.Key).IsRequired().HasMaxLength(50);
        builder.Property(w => w.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(w => w.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(w => w.Icon).HasMaxLength(100);
        builder.Property(w => w.IsSystem).HasDefaultValue(true);
        builder.Property(w => w.IsEnabled).HasDefaultValue(true);
        // Store as string for cross-DB readability (Oracle VARCHAR2, PostgreSQL text, SQL Server nvarchar)
        builder.Property(w => w.Type)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(WorkspaceType.Admin);


        // Key is the natural sync identifier — globally unique
        builder.HasIndex(w => w.Key).IsUnique();
        builder.HasIndex(w => w.SortOrder);
        builder.HasIndex(w => w.IsEnabled);
        builder.HasIndex(w => w.IsDeleted);
    }
}

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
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

public class TenantDomainConfiguration : IEntityTypeConfiguration<TenantDomain>
{
    public void Configure(EntityTypeBuilder<TenantDomain> builder)
    {
        builder.ToTable("TenantDomains");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Domain).IsRequired().HasMaxLength(253);
        builder.Property(d => d.Type).IsRequired().HasMaxLength(10);
        builder.Property(d => d.VerificationToken).HasMaxLength(200);

        // Globally unique domain
        builder.HasIndex(d => d.Domain).IsUnique();
        builder.HasIndex(d => d.TenantId);
        builder.HasIndex(d => new { d.TenantId, d.IsPrimary });

        builder
            .HasOne(d => d.Tenant)
            .WithMany(t => t.Domains)
            .HasForeignKey(d => d.TenantId)
            .OnDelete(DeleteBehavior.Cascade);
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

        builder
            .HasOne(rt => rt.User)
            .WithMany()
            .HasForeignKey(rt => rt.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(rt => rt.Admin)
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

        builder
            .HasOne(o => o.User)
            .WithMany()
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(o => o.Admin)
            .WithMany()
            .HasForeignKey(o => o.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
    public void Configure(EntityTypeBuilder<MenuItem> builder)
    {
        builder.ToTable("MenuItems");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Slug).IsRequired().HasMaxLength(100);
        builder.Property(m => m.NameEn).IsRequired().HasMaxLength(200);
        builder.Property(m => m.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(m => m.Href).HasMaxLength(500);
        builder.Property(m => m.Icon).HasMaxLength(100);
        builder.Property(m => m.Resource).HasMaxLength(100);
        builder.Property(m => m.TenantScopeJson).HasMaxLength(2000);
        builder.Property(m => m.FeatureFlag).HasMaxLength(100);
        builder.Property(m => m.RequiresTenantContext).HasDefaultValue(false);
        builder.Property(m => m.IsSystem).HasDefaultValue(true);

        builder.HasIndex(m => m.Slug).IsUnique();
        builder.HasIndex(m => m.IsDeleted);
        builder.HasIndex(m => m.ParentMenuItemId);
        builder.HasIndex(m => m.WorkspaceId);

        // Self-referencing relationship
        builder
            .HasOne(m => m.ParentMenuItem)
            .WithMany(m => m.Children)
            .HasForeignKey(m => m.ParentMenuItemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // Workspace FK — nullable so existing items without a workspace keep working
        builder
            .HasOne(m => m.Workspace)
            .WithMany(w => w.MenuItems)
            .HasForeignKey(m => m.WorkspaceId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class TenantPermissionConfiguration : IEntityTypeConfiguration<TenantPermission>
{
    public void Configure(EntityTypeBuilder<TenantPermission> builder)
    {
        builder.ToTable("TenantPermissions");

        // Guid PK from AuditableEntity<Guid>
        builder.HasKey(tp => tp.Id);

        // Preserve original composite uniqueness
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

public class RoleMenuItemConfiguration : IEntityTypeConfiguration<RoleMenuItem>
{
    public void Configure(EntityTypeBuilder<RoleMenuItem> builder)
    {
        builder.ToTable("RoleMenuItems");

        // Guid PK from AuditableEntity<Guid>
        builder.HasKey(rm => rm.Id);

        // Preserve original composite uniqueness
        builder.HasIndex(rm => new { rm.RoleId, rm.MenuItemId }).IsUnique();

        builder.HasIndex(rm => rm.RoleId);
        builder.HasIndex(rm => rm.MenuItemId);

        builder
            .HasOne(rm => rm.Role)
            .WithMany(r => r.RoleMenuItems)
            .HasForeignKey(rm => rm.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(rm => rm.MenuItem)
            .WithMany(m => m.RoleMenuItems)
            .HasForeignKey(rm => rm.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

// ═══════════════════════════════════════════════════════════════
// User Groups Configurations
// ═══════════════════════════════════════════════════════════════

public class UserGroupConfiguration : IEntityTypeConfiguration<UserGroup>
{
    public void Configure(EntityTypeBuilder<UserGroup> builder)
    {
        builder.ToTable("UserGroups");
        builder.HasKey(g => g.Id);

        builder.Property(g => g.NameEn).IsRequired().HasMaxLength(100);
        builder.Property(g => g.NameAr).IsRequired().HasMaxLength(100);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.Property(g => g.DescriptionEn).HasMaxLength(500);
        builder.Property(g => g.DescriptionAr).HasMaxLength(500);

        builder.HasIndex(g => new { g.TenantId, g.Code }).IsUnique();
        builder.HasIndex(g => g.TenantId);
        builder.HasIndex(g => g.IsActive);
        builder.HasIndex(g => g.IsDeleted);

        builder
            .HasOne(g => g.Tenant)
            .WithMany(t => t.UserGroups)
            .HasForeignKey(g => g.TenantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class AdminUserGroupConfiguration : IEntityTypeConfiguration<AdminUserGroup>
{
    public void Configure(EntityTypeBuilder<AdminUserGroup> builder)
    {
        builder.ToTable("AdminUserGroups");
        builder.HasKey(aug => aug.Id);

        builder.HasIndex(aug => new { aug.AdminId, aug.UserGroupId }).IsUnique();
        builder.HasIndex(aug => aug.AdminId);
        builder.HasIndex(aug => aug.UserGroupId);
        builder.HasIndex(aug => aug.IsDeleted);

        builder
            .HasOne(aug => aug.Admin)
            .WithMany(a => a.AdminUserGroups)
            .HasForeignKey(aug => aug.AdminId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(aug => aug.UserGroup)
            .WithMany(g => g.AdminUserGroups)
            .HasForeignKey(aug => aug.UserGroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class UserGroupRoleConfiguration : IEntityTypeConfiguration<UserGroupRole>
{
    public void Configure(EntityTypeBuilder<UserGroupRole> builder)
    {
        builder.ToTable("UserGroupRoles");
        builder.HasKey(ugr => ugr.Id);

        builder.HasIndex(ugr => new { ugr.UserGroupId, ugr.RoleId }).IsUnique();
        builder.HasIndex(ugr => ugr.UserGroupId);
        builder.HasIndex(ugr => ugr.RoleId);
        builder.HasIndex(ugr => ugr.IsDeleted);

        builder
            .HasOne(ugr => ugr.UserGroup)
            .WithMany(g => g.UserGroupRoles)
            .HasForeignKey(ugr => ugr.UserGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(ugr => ugr.Role)
            .WithMany(r => r.UserGroupRoles)
            .HasForeignKey(ugr => ugr.RoleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class UserGroupRestrictionConfiguration : IEntityTypeConfiguration<UserGroupRestriction>
{
    public void Configure(EntityTypeBuilder<UserGroupRestriction> builder)
    {
        builder.ToTable("UserGroupRestrictions");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.PermissionCode).IsRequired().HasMaxLength(100);
        builder.Property(r => r.RestrictedFieldsJson).IsRequired().HasMaxLength(2000);

        builder.HasIndex(r => r.UserGroupId);
        builder.HasIndex(r => r.IsDeleted);

        builder
            .HasOne(r => r.UserGroup)
            .WithMany(g => g.UserGroupRestrictions)
            .HasForeignKey(r => r.UserGroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

// ═══════════════════════════════════════════════════════════════
// Dashboard Preset Configuration
// ═══════════════════════════════════════════════════════════════

public class DashboardPresetConfiguration : IEntityTypeConfiguration<DashboardPreset>
{
    public void Configure(EntityTypeBuilder<DashboardPreset> builder)
    {
        builder.ToTable("DashboardPresets");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Slug).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Category).HasMaxLength(50);
        builder.Property(p => p.ThemeDataJson).HasMaxLength(50000);
        builder.Property(p => p.AccentColor).HasMaxLength(20);
        builder.Property(p => p.PreviewImageUrl).HasMaxLength(500);
        builder.Property(p => p.TagsJson).HasMaxLength(500);

        builder.HasIndex(p => p.Slug).IsUnique();
        builder.HasIndex(p => p.TenantId);
        builder.HasIndex(p => p.IsSystem);
        builder.HasIndex(p => p.Category);
        builder.HasIndex(p => p.IsDeleted);
        builder.HasIndex(p => new { p.TenantId, p.IsDeleted, p.IsActive });

        builder
            .HasOne(p => p.Tenant)
            .WithMany()
            .HasForeignKey(p => p.TenantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

// ═══════════════════════════════════════════════════════════════
// Webhook Configurations
// ═══════════════════════════════════════════════════════════════

public class WebhookSubscriptionConfiguration : IEntityTypeConfiguration<Core.Domain.Entities.WebhookSubscription>
{
    public void Configure(EntityTypeBuilder<Core.Domain.Entities.WebhookSubscription> builder)
    {
        builder.ToTable("WebhookSubscriptions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Url).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Secret).HasMaxLength(128).IsRequired();
        builder.Property(x => x.PreviousSecret).HasMaxLength(128);
        builder.Property(x => x.LastDeliveryStatus).HasMaxLength(200);

        // Fix EF Core warning: collection with value converter must have a value comparer
        // so that change tracking correctly detects mutations to the Events array.
        // Pass both the converter and comparer directly to HasConversion.
        var converter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<string[], string>(
            v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
            v => System.Text.Json.JsonSerializer.Deserialize<string[]>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? Array.Empty<string>()
        );
        var comparer = new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<string[]>(
            (c1, c2) => (c1 ?? Array.Empty<string>()).SequenceEqual(c2 ?? Array.Empty<string>()),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToArray()
        );

        builder.Property(x => x.Events)
            .HasConversion(converter, comparer)
            .HasMaxLength(4000);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.IsActive);
        builder.HasIndex(x => new { x.IsActive, x.TenantId });
    }
}

public class WebhookDeliveryLogConfiguration : IEntityTypeConfiguration<Core.Domain.Entities.WebhookDeliveryLog>
{
    public void Configure(EntityTypeBuilder<Core.Domain.Entities.WebhookDeliveryLog> builder)
    {
        builder.ToTable("WebhookDeliveryLogs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
        builder.Property(x => x.RequestUrl).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.ResponseBody).HasMaxLength(2048);
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);

        // Critical composite index for retry job: find Retrying + due items
        // No HasFilter — cross-DB safe (Oracle doesn't support filtered indexes)
        builder.HasIndex(x => new { x.Status, x.NextRetryAt });
        builder.HasIndex(x => x.SubscriptionId);
        builder.HasIndex(x => x.EventDeliveryId);
        builder.HasIndex(x => x.EventTenantId);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => new { x.SubscriptionId, x.CreatedAt });

        // FK cascade: deleting a subscription cascades to all its delivery logs
        builder.HasOne(x => x.Subscription)
            .WithMany()
            .HasForeignKey(x => x.SubscriptionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
