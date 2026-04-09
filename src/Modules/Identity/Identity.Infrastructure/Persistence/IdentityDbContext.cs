using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Identity module database context.
/// Inherits from BaseDbContext for automatic:
/// - Soft delete handling
/// - Audit fields (with user tracking)
/// - Database provider conventions (SQL Server/Oracle/PostgreSQL)
/// Implements IAuditDbContext for audit logging.
/// </summary>
public abstract class IdentityDbContext : BaseDbContext, IAuditDbContext, INotificationDbContext, IPluginDbContext
{
    public IdentityDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    // Identity Entities
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<AdminRole> AdminRoles => Set<AdminRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<TenantPermission> TenantPermissions => Set<TenantPermission>();
    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();
    public DbSet<RoleMenuItem> RoleMenuItems => Set<RoleMenuItem>();
    public DbSet<TenantMenuOverride> TenantMenuOverrides => Set<TenantMenuOverride>();

    // Customization System
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<LoginTheme> LoginThemes => Set<LoginTheme>();
    public DbSet<SettingsAuditLog> SettingsAuditLogs => Set<SettingsAuditLog>();

    // Theme Marketplace
    public DbSet<TenantThemeFavorite> TenantThemeFavorites => Set<TenantThemeFavorite>();
    public DbSet<ThemeApplyLog> ThemeApplyLogs => Set<ThemeApplyLog>();
    public DbSet<LoginThemePurchase> LoginThemePurchases => Set<LoginThemePurchase>();

    // Dashboard Builder
    public DbSet<DashboardPreset> DashboardPresets => Set<DashboardPreset>();

    // Plugin System (IPluginDbContext implementation)
    public DbSet<InstalledPlugin> InstalledPlugins => Set<InstalledPlugin>();
    public DbSet<PluginConfiguration> PluginConfigurations => Set<PluginConfiguration>();


    // User Groups
    public DbSet<UserGroup> UserGroups => Set<UserGroup>();
    public DbSet<AdminUserGroup> AdminUserGroups => Set<AdminUserGroup>();
    public DbSet<UserGroupRole> UserGroupRoles => Set<UserGroupRole>();
    public DbSet<UserGroupRestriction> UserGroupRestrictions => Set<UserGroupRestriction>();

    // Audit Log
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Notification (INotificationDbContext)
    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    // Messaging & Communication Center (Phase 10)
    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();
    public DbSet<SentEmailLog> SentEmailLogs => Set<SentEmailLog>();

    // Webhook System (Phase 10.5)
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<WebhookDeliveryLog> WebhookDeliveryLogs => Set<WebhookDeliveryLog>();

    // Unified Identity System
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();
    public DbSet<IdentityProvider> IdentityProviders => Set<IdentityProvider>();
    public DbSet<OAuthApplication> OAuthApplications => Set<OAuthApplication>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply tenant isolation filters (runtime-evaluated per query)
        ApplyTenantFilters(modelBuilder);

        // Configure indexes
        ConfigureIndexes(modelBuilder);

        // Configure TenantSettings one-to-one relationship
        modelBuilder
            .Entity<Tenant>()
            .HasOne(t => t.Settings)
            .WithOne(s => s.Tenant)
            .HasForeignKey<TenantSettings>(s => s.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        // Configure SettingsAuditLog relationships
        modelBuilder.Entity<SettingsAuditLog>(entity =>
        {
            entity
                .HasOne(a => a.Tenant)
                .WithMany()
                .HasForeignKey(a => a.TenantId)
                .IsRequired(false)  // Nullable: system-level changes have no tenant
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(a => a.ChangedByAdmin)
                .WithMany()
                .HasForeignKey(a => a.ChangedByAdminId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // Configure ExternalLogin relationships
        modelBuilder.Entity<ExternalLogin>(entity =>
        {
            entity
                .HasOne(e => e.Admin)
                .WithMany()
                .HasForeignKey(e => e.AdminId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(e => e.IdentityProvider)
                .WithMany(ip => ip.ExternalLogins)
                .HasForeignKey(e => e.IdentityProviderId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure IdentityProvider → Tenant relationship
        modelBuilder.Entity<IdentityProvider>(entity =>
        {
            entity
                .HasOne(ip => ip.Tenant)
                .WithMany()
                .HasForeignKey(ip => ip.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure OAuthApplication → Tenant relationship
        modelBuilder.Entity<OAuthApplication>(entity =>
        {
            entity
                .HasOne(oa => oa.Tenant)
                .WithMany()
                .HasForeignKey(oa => oa.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // OpenIddict EF Core stores
        modelBuilder.UseOpenIddict();

        if (Database.IsOracle())
        {
            modelBuilder.Entity<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreToken>(
                entity =>
                {
                    entity.Property(e => e.Payload).HasColumnType("NCLOB");
                    entity.Property(e => e.Properties).HasColumnType("NCLOB");
                }
            );

            modelBuilder.Entity<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreApplication>(
                entity =>
                {
                    entity.Property(e => e.Properties).HasColumnType("NCLOB");
                    entity.Property(e => e.RedirectUris).HasColumnType("NCLOB");
                    entity.Property(e => e.PostLogoutRedirectUris).HasColumnType("NCLOB");
                    entity.Property(e => e.Permissions).HasColumnType("NCLOB");
                    entity.Property(e => e.Requirements).HasColumnType("NCLOB");
                }
            );

            modelBuilder.Entity<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization>(
                entity =>
                {
                    entity.Property(e => e.Properties).HasColumnType("NCLOB");
                    entity.Property(e => e.Scopes).HasColumnType("NCLOB");
                }
            );

            modelBuilder.Entity<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreScope>(
                entity =>
                {
                    entity.Property(e => e.Properties).HasColumnType("NCLOB");
                    entity.Property(e => e.Resources).HasColumnType("NCLOB");
                }
            );
        }
    }

    private void ConfigureIndexes(ModelBuilder modelBuilder)
    {
        // ═══════════════════════════════════════════════════════════════
        // NOTE: Admin, User, Role, RolePermission, AdminRole, Tenant
        // indexes are defined in EntityConfigurations.cs (IEntityTypeConfiguration).
        // Only entities NOT configured via IEntityTypeConfiguration are indexed here.
        // ═══════════════════════════════════════════════════════════════

        // Permission index (no IEntityTypeConfiguration)
        modelBuilder
            .Entity<Permission>()
            .HasIndex(p => new { p.Resource, p.Action })
            .IsUnique();

        // RefreshToken index (no IEntityTypeConfiguration)
        modelBuilder.Entity<RefreshToken>().HasIndex(t => t.Token).IsUnique();

        // OtpCode index (no IEntityTypeConfiguration)
        modelBuilder
            .Entity<OtpCode>()
            .HasIndex(o => new
            {
                o.Email,
                o.Purpose,
                o.ExpiresAt,
            });

        // ─── AuditLog indexes ────────────────────────────────────────
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.Timestamp);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.UserId);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.EventType);
        modelBuilder.Entity<AuditLog>().HasIndex(a => new { a.Endpoint, a.Timestamp });
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.CorrelationId);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.TenantId);
        modelBuilder.Entity<AuditLog>().HasIndex(a => new { a.EventType, a.Timestamp });
        modelBuilder.Entity<AuditLog>().HasIndex(a => new { a.TenantId, a.Timestamp });

        // ─── UserNotification indexes ────────────────────────────────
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

        // ─── NotificationPreference indexes ──────────────────────────
        modelBuilder
            .Entity<NotificationPreference>()
            .HasIndex(p => new
            {
                p.UserId,
                p.Channel,
                p.Category,
            })
            .IsUnique();
        modelBuilder
            .Entity<NotificationPreference>()
            .Property(p => p.Channel)
            .HasConversion<string>()
            .HasMaxLength(20);
        modelBuilder
            .Entity<NotificationPreference>()
            .Property(p => p.Category)
            .HasConversion<string>()
            .HasMaxLength(20);

        // ─── TenantMenuOverride indexes ──────────────────────────────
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

        // MenuOverrideScope stored as string for readability
        modelBuilder
            .Entity<TenantMenuOverride>()
            .Property(o => o.Scope)
            .HasConversion<string>()
            .HasMaxLength(50);

        // MessageTemplate indexes
        modelBuilder
            .Entity<MessageTemplate>()
            .HasIndex(t => new
            {
                t.Key,
                t.Language,
                t.TenantId,
            })
            .IsUnique();
        modelBuilder
            .Entity<MessageTemplate>()
            .Property(t => t.Channel)
            .HasConversion<string>()
            .HasMaxLength(10);

        // SentEmailLog indexes
        modelBuilder.Entity<SentEmailLog>().HasIndex(l => l.SentByAdminId);
        modelBuilder.Entity<SentEmailLog>().HasIndex(l => l.CreatedAt);
        modelBuilder
            .Entity<SentEmailLog>()
            .Property(l => l.Status)
            .HasConversion<string>()
            .HasMaxLength(20);
        modelBuilder
            .Entity<SentEmailLog>()
            .Property(l => l.RecipientType)
            .HasConversion<string>()
            .HasMaxLength(20);

        // ─── Webhook Subscriptions ───────────────────────────────
        modelBuilder.Entity<WebhookSubscription>(entity =>
        {
            entity.ToTable("WebhookSubscriptions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Url).IsRequired().HasMaxLength(2048);
            entity.Property(s => s.Secret).IsRequired().HasMaxLength(128);
            entity.Property(s => s.PreviousSecret).HasMaxLength(128);
            entity.Property(s => s.Description).HasMaxLength(500);
            entity.Property(s => s.LastDeliveryStatus).HasMaxLength(200);

            // Store Events[] as JSON
            entity
                .Property(s => s.Events)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v =>
                        JsonSerializer.Deserialize<string[]>(v, (JsonSerializerOptions?)null)
                        ?? Array.Empty<string>()
                );

            if (Database.IsOracle())
            {
                entity.Property(s => s.Events).HasColumnType("NCLOB");
            }

            entity.HasIndex(s => s.TenantId);
            entity.HasIndex(s => s.IsActive);
            entity.HasIndex(s => s.IsDeleted);
        });

        // ─── Webhook Delivery Logs ───────────────────────────────
        modelBuilder.Entity<WebhookDeliveryLog>(entity =>
        {
            entity.ToTable("WebhookDeliveryLogs");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.EventType).IsRequired().HasMaxLength(200);
            entity.Property(l => l.RequestUrl).IsRequired().HasMaxLength(2048);
            entity.Property(l => l.ResponseBody).HasMaxLength(2048);
            entity.Property(l => l.ErrorMessage).HasMaxLength(2000);

            entity.HasIndex(l => new { l.SubscriptionId, l.CreatedAt });
            entity.HasIndex(l => l.IsSuccess);

            entity
                .HasOne(l => l.Subscription)
                .WithMany()
                .HasForeignKey(l => l.SubscriptionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── ExternalLogin indexes ───────────────────────────────
        modelBuilder.Entity<ExternalLogin>(entity =>
        {
            // Primary lookup: find linked account by external provider + key
            entity.HasIndex(e => new { e.ProviderName, e.ProviderKey }).IsUnique();

            // Admin's linked accounts
            entity.HasIndex(e => e.AdminId);

            // User's linked accounts
            entity.HasIndex(e => e.UserId);

            // Look up by provider config
            entity.HasIndex(e => e.IdentityProviderId);
        });

        // ─── IdentityProvider indexes ────────────────────────────
        modelBuilder.Entity<IdentityProvider>(entity =>
        {
            // Slug must be unique within tenant scope
            entity.HasIndex(ip => new { ip.Slug, ip.TenantId }).IsUnique();

            // Query providers for login page
            entity.HasIndex(ip => ip.TenantId);
            entity.HasIndex(ip => ip.EnabledForAdmins);
            entity.HasIndex(ip => ip.EnabledForUsers);
        });

        // ─── OAuthApplication indexes ────────────────────────────
        modelBuilder.Entity<OAuthApplication>(entity =>
        {
            // client_id must be globally unique
            entity.HasIndex(oa => oa.ClientId).IsUnique();

            // Tenant-scoped queries
            entity.HasIndex(oa => oa.TenantId);
        });

        // ─── LoginTheme indexes ──────────────────────────────────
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

            entity.Property(t => t.PricingType)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(t => t.Price).HasPrecision(18, 2);
        });

        // ─── LoginThemePurchase indexes + relationships ───────────
        modelBuilder.Entity<LoginThemePurchase>(entity =>
        {
            entity.HasIndex(p => new { p.TenantId, p.LoginThemeId }).IsUnique();
            entity.HasIndex(p => p.TenantId);
            entity.HasIndex(p => p.LoginThemeId);

            entity.Property(p => p.PaidAmount).HasPrecision(18, 2);

            entity.HasOne(p => p.LoginTheme)
                .WithMany()
                .HasForeignKey(p => p.LoginThemeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── TenantThemeFavorite indexes + relationships ─────────
        modelBuilder.Entity<TenantThemeFavorite>(entity =>
        {
            entity.HasIndex(f => new { f.AdminId, f.LoginThemeId }).IsUnique();
            entity.HasIndex(f => f.TenantId);
            entity.HasIndex(f => f.AdminId);

            entity.HasOne(f => f.Tenant)
                .WithMany()
                .HasForeignKey(f => f.TenantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(f => f.Admin)
                .WithMany()
                .HasForeignKey(f => f.AdminId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(f => f.LoginTheme)
                .WithMany()
                .HasForeignKey(f => f.LoginThemeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ─── ThemeApplyLog indexes + relationships ───────────────
        modelBuilder.Entity<ThemeApplyLog>(entity =>
        {
            entity.HasIndex(l => l.TenantId);
            entity.HasIndex(l => l.LoginThemeId);
            entity.HasIndex(l => new { l.TenantId, l.AppliedAt });
            entity.HasIndex(l => l.ThemeSlug);

            entity.HasOne(l => l.Tenant)
                .WithMany()
                .HasForeignKey(l => l.TenantId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(l => l.Admin)
                .WithMany()
                .HasForeignKey(l => l.AdminId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(l => l.LoginTheme)
                .WithMany()
                .HasForeignKey(l => l.LoginThemeId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ─── SettingsAuditLog indexes ────────────────────────────
        modelBuilder.Entity<SettingsAuditLog>(entity =>
        {
            entity.HasIndex(a => a.TenantId);
            entity.HasIndex(a => a.ChangedByAdminId);
            entity.HasIndex(a => new { a.TenantId, a.ChangedAt });
            entity.HasIndex(a => new { a.TenantId, a.VersionNumber });
        });

        // ─── Plugin System ───────────────────────────────────────
        modelBuilder.Entity<InstalledPlugin>(entity =>
        {
            entity.ToTable("InstalledPlugins");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.PluginId).IsRequired().HasMaxLength(200);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(200);
            entity.Property(p => p.Version).IsRequired().HasMaxLength(50);
            entity.Property(p => p.Author).HasMaxLength(200);
            entity.Property(p => p.Description).HasMaxLength(1000);
            entity.Property(p => p.ManifestJson).HasMaxLength(4000);
            entity.Property(p => p.RequiredPermissionsJson).HasMaxLength(4000);
            entity.Property(p => p.ExtensionPoints).HasMaxLength(2000);
            entity.Property(p => p.SubscribedEvents).HasMaxLength(2000);
            entity.Property(p => p.IconUrl).HasMaxLength(500);
            entity.Property(p => p.LastError).HasMaxLength(2000);

            entity.Property(p => p.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            // Oracle EF provider bug: HasMaxLength alone still generates CLOB.
            // Explicit HasColumnType is required for all indexed string fields.
            if (Database.IsOracle())
            {
                entity.Property(p => p.PluginId).HasColumnType("NVARCHAR2(200)");
                entity.Property(p => p.Name).HasColumnType("NVARCHAR2(200)");
                entity.Property(p => p.Version).HasColumnType("NVARCHAR2(50)");
                entity.Property(p => p.Author).HasColumnType("NVARCHAR2(200)");
                entity.Property(p => p.Description).HasColumnType("NVARCHAR2(1000)");
                entity.Property(p => p.ExtensionPoints).HasColumnType("NVARCHAR2(2000)");
                entity.Property(p => p.SubscribedEvents).HasColumnType("NVARCHAR2(2000)");
                entity.Property(p => p.IconUrl).HasColumnType("NVARCHAR2(500)");
                entity.Property(p => p.LastError).HasColumnType("NVARCHAR2(2000)");
                entity.Property(p => p.Status).HasColumnType("NVARCHAR2(30)");
                // Large JSON fields — NCLOB (not indexed, so LOB is fine)
                entity.Property(p => p.ManifestJson).HasColumnType("NCLOB");
                entity.Property(p => p.RequiredPermissionsJson).HasColumnType("NCLOB");
            }

            entity.HasIndex(p => p.PluginId);
            entity.HasIndex(p => p.TenantId);
            entity.HasIndex(p => p.Status);
            entity.HasIndex(p => new { p.TenantId, p.PluginId }).IsUnique();
        });

        modelBuilder.Entity<PluginConfiguration>(entity =>
        {
            entity.ToTable("PluginConfigurations");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Key).IsRequired().HasMaxLength(200);
            entity.Property(c => c.Value).HasMaxLength(4000);
            entity.Property(c => c.DisplayName).HasMaxLength(200);
            entity.Property(c => c.Description).HasMaxLength(500);

            // Oracle EF provider: explicit column types for indexed fields
            if (Database.IsOracle())
            {
                entity.Property(c => c.Key).HasColumnType("NVARCHAR2(200)");
                entity.Property(c => c.Value).HasColumnType("NCLOB");
                entity.Property(c => c.DisplayName).HasColumnType("NVARCHAR2(200)");
                entity.Property(c => c.Description).HasColumnType("NVARCHAR2(500)");
            }

            entity.HasIndex(c => new { c.InstalledPluginId, c.Key }).IsUnique();
            entity.HasIndex(c => c.TenantId);

            entity.HasOne(c => c.InstalledPlugin)
                .WithMany()
                .HasForeignKey(c => c.InstalledPluginId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    // ─── INotificationDbContext Query Methods ───────────────────

    /// <inheritdoc />
    public async Task<List<Guid>> GetUserIdsByRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        return await AdminRoles
            .Where(ar => ar.RoleId == roleId)
            .Select(ar => ar.AdminId)
            .Distinct()
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetUserIdsByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await Admins
            .Where(a => a.TenantId == tenantId && !a.IsDeleted)
            .Select(a => a.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetAllUserIdsAsync(CancellationToken ct = default)
    {
        return await Admins.Where(a => !a.IsDeleted).Select(a => a.Id).ToListAsync(ct);
    }
}
