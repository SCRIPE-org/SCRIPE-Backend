// FILE-EXCEPTION: file length
using System.Linq;
using System.Security.Cryptography;
using System.Text;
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
public abstract class IdentityDbContext : BaseDbContext, IAuditDbContext, INotificationDbContext
{
    public IdentityDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Identity";

    /// <summary>
    /// Dedicated schema for the Identity module (default: "identity").
    /// </summary>
    protected override string? Schema => base.Schema ?? "identity";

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
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<TenantPermission> TenantPermissions => Set<TenantPermission>();
    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();
    public DbSet<TenantDomain> TenantDomains => Set<TenantDomain>();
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

    // Workspace Pinning
    public DbSet<AdminWorkspacePin> AdminWorkspacePins => Set<AdminWorkspacePin>();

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

    // Unified Identity System
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();
    public DbSet<IdentityProvider> IdentityProviders => Set<IdentityProvider>();
    public DbSet<OAuthApplication> OAuthApplications => Set<OAuthApplication>();

    // Auth Redesign: Passkey / QR Login
    public DbSet<AdminPasskey> AdminPasskeys => Set<AdminPasskey>();
    public DbSet<WebAuthnChallenge> WebAuthnChallenges => Set<WebAuthnChallenge>();
    public DbSet<QrLoginSession> QrLoginSessions => Set<QrLoginSession>();

    // Self-Service Signup Sessions
    public DbSet<SignupSession> SignupSessions => Set<SignupSession>();

    // Identity Context Extensions (tenant memberships, scope grants, device registrations)
    public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();
    public DbSet<ScopeGrant> ScopeGrants => Set<ScopeGrant>();
    public DbSet<OperationalScopeGrant> OperationalScopeGrants => Set<OperationalScopeGrant>();
    public DbSet<DeviceRegistration> DeviceRegistrations => Set<DeviceRegistration>();

    // Enterprise Account Console v4.0 Bounded Entities
    public DbSet<PersonalAccessToken> PersonalAccessTokens => Set<PersonalAccessToken>();
    public DbSet<AdminSecurityProfile> AdminSecurityProfiles => Set<AdminSecurityProfile>();
    public DbSet<AdminPreference> AdminPreferences => Set<AdminPreference>();
    public DbSet<AdminDelegation> AdminDelegations => Set<AdminDelegation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply tenant isolation filters (runtime-evaluated per query)
        ApplyTenantFilters(modelBuilder);

        // Configure indexes
        ConfigureIndexes(modelBuilder);
        ApplyProviderSpecificIndexFilters(modelBuilder);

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
                .IsRequired(false) // Nullable: system-level changes have no tenant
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

        // ─── ExternalLogin indexes ───────────────────────────────
        modelBuilder.Entity<ExternalLogin>(entity =>
        {
            // Primary lookup: find linked account by external provider + key
            entity.HasIndex(e => new { e.ProviderName, e.ProviderKey });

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

            entity.Property(t => t.PricingType).HasConversion<string>().HasMaxLength(20);

            entity.Property(t => t.Price).HasPrecision(18, 2);
        });

        // ─── LoginThemePurchase indexes + relationships ───────────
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

        // ─── TenantThemeFavorite indexes + relationships ─────────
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

        // ─── ThemeApplyLog indexes + relationships ───────────────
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

        // ─── SettingsAuditLog indexes ────────────────────────────
        modelBuilder.Entity<SettingsAuditLog>(entity =>
        {
            entity.HasIndex(a => a.TenantId);
            entity.HasIndex(a => a.ChangedByAdminId);
            entity.HasIndex(a => new { a.TenantId, a.ChangedAt });
            entity.HasIndex(a => new { a.TenantId, a.VersionNumber });
        });

        // ─── AdminWorkspacePin indexes + relationships ───────────────
        modelBuilder.Entity<AdminWorkspacePin>(entity =>
        {
            // One admin cannot pin the same workspace twice in the same tenant context.
            // TenantId = null means platform-level pin, GUID means tenant-scoped pin.
            entity
                .HasIndex(p => new
                {
                    p.AdminId,
                    p.TenantId,
                    p.WorkspaceId,
                })
                .IsUnique();

            // Fast lookup: all pins for a given admin in a given tenant context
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

    // ─── INotificationDbContext Query Methods ───────────────────

    /// <inheritdoc />
    public async Task<List<Guid>> GetUserIdsByRoleAsync(
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await (
            from assignment in AdminRoles.IgnoreQueryFilters().AsNoTracking()
            join admin in Admins.IgnoreQueryFilters().AsNoTracking()
                on assignment.AdminId equals admin.Id
            join role in Roles.IgnoreQueryFilters().AsNoTracking()
                on assignment.RoleId equals role.Id
            where
                assignment.RoleId == roleId
                && !assignment.IsDeleted
                && !admin.IsDeleted
                && admin.TenantId == tenantId
                && !role.IsDeleted
                && (role.TenantId == null || role.TenantId == tenantId)
                && (assignment.TenantId == null || assignment.TenantId == tenantId)
            select admin.Id
        )
            .Distinct()
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public Task<bool> IsRecipientInTenantScopeAsync(
        Guid recipientId,
        Guid? tenantId,
        CancellationToken ct = default
    ) =>
        Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                admin => admin.Id == recipientId && !admin.IsDeleted && admin.TenantId == tenantId,
                ct
            );

    /// <inheritdoc />
    public async Task<List<Guid>> GetUserIdsByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && !a.IsDeleted)
            .Select(a => a.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetAllUserIdsAsync(CancellationToken ct = default)
    {
        return await Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted)
            .Select(a => a.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<string?> GetRecipientEmailAsync(
        Guid recipientId,
        CancellationToken ct = default
    )
    {
        var adminEmail = await Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == recipientId && !a.IsDeleted)
            .Select(a => a.Email)
            .FirstOrDefaultAsync(ct);

        if (!string.IsNullOrWhiteSpace(adminEmail))
            return adminEmail;

        return await Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.Id == recipientId && !u.IsDeleted)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(ct);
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
        }
        else if (Provider == DatabaseProvider.PostgreSql)
        {
            modelBuilder
                .Entity<RolePermission>()
                .HasIndex(rp => new { rp.RoleId, rp.PermissionId })
                .HasFilter("\"is_deleted\" = false")
                .IsUnique();
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        HashRefreshTokensInTracker();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        HashRefreshTokensInTracker();
        return base.SaveChanges();
    }

    private void HashRefreshTokensInTracker()
    {
        var entries = ChangeTracker
            .Entries<RefreshToken>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .ToList();

        foreach (var entry in entries)
        {
            var entity = entry.Entity;
            if (entry.State == EntityState.Added || entry.Property(x => x.Token).IsModified)
            {
                entity.Token = HashToken(entity.Token);
            }
            if (
                entity.ReplacedByToken != null
                && (
                    entry.State == EntityState.Added
                    || entry.Property(x => x.ReplacedByToken).IsModified
                )
            )
            {
                entity.ReplacedByToken = HashToken(entity.ReplacedByToken);
            }
        }
    }

    private static string HashToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return token;
        // Avoid double-hashing if it's already a 64-character hex string
        if (
            token.Length == 64
            && token.All(c =>
                (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')
            )
        )
        {
            return token.ToLowerInvariant();
        }
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
