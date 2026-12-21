using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Provider-aware EF Core index configurations and partial filter expressions for <see cref="IdentityDbContext"/>.
/// </summary>
public abstract partial class IdentityDbContext
{
    private static void ConfigureIndexes(ModelBuilder modelBuilder)
    {
        // Entities with IEntityTypeConfiguration classes define their own indexes there.
        modelBuilder.Entity<Permission>().HasIndex(p => new { p.Resource, p.Action }).IsUnique();

        modelBuilder.Entity<RefreshToken>().HasIndex(t => t.Token).IsUnique();

        modelBuilder
            .Entity<OtpCode>()
            .HasIndex(o => new
            {
                o.Email,
                o.Purpose,
                o.ExpiresAt,
            });

        modelBuilder.Entity<AuditLog>().HasIndex(a => a.Timestamp);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.UserId);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.EventType);
        modelBuilder.Entity<AuditLog>().HasIndex(a => new { a.Endpoint, a.Timestamp });
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.CorrelationId);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.TenantId);
        modelBuilder.Entity<AuditLog>().HasIndex(a => new { a.EventType, a.Timestamp });
        modelBuilder.Entity<AuditLog>().HasIndex(a => new { a.TenantId, a.Timestamp });

        modelBuilder
            .Entity<UserNotification>()
            .HasIndex(n => new
            {
                n.UserId,
                n.IsRead,
                n.CreatedAt,
            });
        modelBuilder.Entity<UserNotification>().HasIndex(n => n.CreatedAt);
        modelBuilder
            .Entity<UserNotification>()
            .Property(n => n.Type)
            .HasConversion<string>()
            .HasMaxLength(20);
        modelBuilder
            .Entity<UserNotification>()
            .Property(n => n.Category)
            .HasConversion<string>()
            .HasMaxLength(20);

        modelBuilder
            .Entity<TenantMenuOverride>()
            .HasIndex(o => new
            {
                o.MenuItemId,
                o.TenantId,
                o.AdminId,
            })
            .IsUnique();
        modelBuilder.Entity<TenantMenuOverride>().HasIndex(o => o.Scope);
        modelBuilder.Entity<TenantMenuOverride>().HasIndex(o => o.TenantId);
        modelBuilder.Entity<TenantMenuOverride>().HasIndex(o => o.AdminId);
        modelBuilder
            .Entity<TenantMenuOverride>()
            .Property(o => o.Scope)
            .HasConversion<string>()
            .HasMaxLength(50);

        modelBuilder.Entity<ExternalLogin>(entity =>
        {
            entity.HasIndex(e => new { e.ProviderName, e.ProviderKey });
            entity.HasIndex(e => e.AdminId);
            entity.HasIndex(e => e.CustomerAccountId);
            entity.HasIndex(e => e.IdentityProviderId);
        });

        modelBuilder.Entity<IdentityProvider>(entity =>
        {
            entity.HasIndex(ip => new { ip.Slug, ip.TenantId }).IsUnique();
            entity.HasIndex(ip => ip.TenantId);
            entity.HasIndex(ip => ip.EnabledForAdmins);
            entity.HasIndex(ip => ip.EnabledForCustomerAccounts);
        });

        modelBuilder.Entity<OAuthApplication>(entity =>
        {
            entity.HasIndex(oa => oa.ClientId).IsUnique();
            entity.HasIndex(oa => oa.TenantId);
        });

        modelBuilder.Entity<LoginTheme>(entity =>
        {
            entity.HasIndex(t => t.Slug).IsUnique();
            entity.HasIndex(t => t.IsActive);
            entity.HasIndex(t => t.Category);
            entity.HasIndex(t => t.PricingType);
            entity.HasIndex(t => t.MinTierLevel);
            entity.HasIndex(t => t.TargetIndustry);
            entity.HasIndex(t => t.IsFeatured);
            entity.HasIndex(t => t.IsNew);
            entity.HasIndex(t => new { t.IsActive, t.UsageCount });
            entity.HasIndex(t => new { t.IsActive, t.LikeCount });

            entity.Property(t => t.PricingType).HasConversion<string>().HasMaxLength(20);
            entity.Property(t => t.Price).HasPrecision(18, 2);
        });

        modelBuilder.Entity<LoginThemePurchase>(entity =>
        {
            entity.HasIndex(p => new { p.TenantId, p.LoginThemeId }).IsUnique();
            entity.HasIndex(p => p.TenantId);
            entity.HasIndex(p => p.LoginThemeId);
            entity.Property(p => p.PaidAmount).HasPrecision(18, 2);

            entity
                .HasOne(p => p.LoginTheme)
                .WithMany()
                .HasForeignKey(p => p.LoginThemeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantThemeFavorite>(entity =>
        {
            entity.HasIndex(f => new { f.AdminId, f.LoginThemeId }).IsUnique();
            entity.HasIndex(f => f.TenantId);
            entity.HasIndex(f => f.AdminId);

            entity
                .HasOne(f => f.Tenant)
                .WithMany()
                .HasForeignKey(f => f.TenantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(f => f.Admin)
                .WithMany()
                .HasForeignKey(f => f.AdminId)
                .OnDelete(DeleteBehavior.NoAction);

            entity
                .HasOne(f => f.LoginTheme)
                .WithMany()
                .HasForeignKey(f => f.LoginThemeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ThemeApplyLog>(entity =>
        {
            entity.HasIndex(l => l.TenantId);
            entity.HasIndex(l => l.LoginThemeId);
            entity.HasIndex(l => new { l.TenantId, l.AppliedAt });
            entity.HasIndex(l => l.ThemeSlug);

            entity
                .HasOne(l => l.Tenant)
                .WithMany()
                .HasForeignKey(l => l.TenantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(l => l.Admin)
                .WithMany()
                .HasForeignKey(l => l.AdminId)
                .OnDelete(DeleteBehavior.NoAction);

            entity
                .HasOne(l => l.LoginTheme)
                .WithMany()
                .HasForeignKey(l => l.LoginThemeId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<SettingsAuditLog>(entity =>
        {
            entity.HasIndex(a => a.TenantId);
            entity.HasIndex(a => a.ChangedByAdminId);
            entity.HasIndex(a => new { a.TenantId, a.ChangedAt });
            entity.HasIndex(a => new { a.TenantId, a.VersionNumber });
        });

        modelBuilder.Entity<AdminWorkspacePin>(entity =>
        {
            entity
                .HasIndex(p => new
                {
                    p.AdminId,
                    p.TenantId,
                    p.WorkspaceId,
                })
                .IsUnique();
            entity.HasIndex(p => new { p.AdminId, p.TenantId });

            entity
                .HasOne(p => p.Admin)
                .WithMany()
                .HasForeignKey(p => p.AdminId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(p => p.Workspace)
                .WithMany()
                .HasForeignKey(p => p.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private void ApplyProviderSpecificIndexFilters(ModelBuilder modelBuilder)
    {
        if (Provider == DatabaseProvider.SqlServer)
        {
            modelBuilder
                .Entity<RolePermission>()
                .HasIndex(rp => new { rp.RoleId, rp.PermissionId })
                .HasFilter("\"IsDeleted\" = 0")
                .IsUnique();

            modelBuilder
                .Entity<AdminPasskey>()
                .HasIndex(p => p.CredentialId)
                .HasFilter("\"IsDeleted\" = 0")
                .IsUnique();

            modelBuilder
                .Entity<DeviceRegistration>()
                .HasIndex(d => d.DeviceIdentifier)
                .HasDatabaseName("IX_dev_regs_platform_device")
                .HasFilter("[TenantId] IS NULL")
                .IsUnique();
        }
        else if (Provider == DatabaseProvider.PostgreSql)
        {
            modelBuilder
                .Entity<RolePermission>()
                .HasIndex(rp => new { rp.RoleId, rp.PermissionId })
                .HasFilter("\"is_deleted\" = false")
                .IsUnique();

            modelBuilder
                .Entity<AdminPasskey>()
                .HasIndex(p => p.CredentialId)
                .HasFilter("\"is_deleted\" = false")
                .IsUnique();

            modelBuilder
                .Entity<DeviceRegistration>()
                .HasIndex(d => d.DeviceIdentifier)
                .HasDatabaseName("IX_dev_regs_platform_device")
                .HasFilter("\"tenant_id\" IS NULL")
                .IsUnique();
        }
        else if (Provider == DatabaseProvider.Oracle)
        {
            // Oracle does not support EF Core HasFilter SQL on unique indexes; active-only uniqueness is
            // enforced via function-based unique index IX_ADMIN_PASSKEYS_ACTIVE_CREDENTIAL_ID, and
            // DeviceRegistration uniqueness uses composite IX_dev_regs_tenant_device plus application checks.
            modelBuilder.Entity<AdminPasskey>().HasIndex(p => p.CredentialId);
        }
    }
}
