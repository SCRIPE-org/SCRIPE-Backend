using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Identity module database context.
/// Inherits from BaseDbContext for automatic:
/// - Soft delete handling
/// - Audit fields (with user tracking)
/// - Database provider conventions (SQL Server/Oracle/PostgreSQL)
/// Implements IAuditDbContext for audit logging.
/// </summary>
public class IdentityDbContext : BaseDbContext, IAuditDbContext, INotificationDbContext
{
    public IdentityDbContext(
        DbContextOptions<IdentityDbContext> options,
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
    }

    private static void ConfigureIndexes(ModelBuilder modelBuilder)
    {
        // Admin indexes
        modelBuilder.Entity<Admin>().HasIndex(a => a.Username).IsUnique();

        // User indexes
        modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();

        modelBuilder
            .Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique()
            .HasFilter("Email IS NOT NULL");

        // Role indexes
        modelBuilder.Entity<Role>().HasIndex(r => r.Code).IsUnique();

        // Permission index
        modelBuilder.Entity<Permission>().HasIndex(p => new { p.Resource, p.Action }).IsUnique();

        // Tenant indexes
        modelBuilder.Entity<Tenant>().HasIndex(t => t.Code).IsUnique();

        modelBuilder.Entity<Tenant>().HasIndex(t => t.HierarchyPath);

        // RefreshToken index
        modelBuilder.Entity<RefreshToken>().HasIndex(t => t.Token).IsUnique();

        // OtpCode index
        modelBuilder
            .Entity<OtpCode>()
            .HasIndex(o => new
            {
                o.Email,
                o.Purpose,
                o.ExpiresAt,
            });

        // AdminRole composite index
        modelBuilder
            .Entity<AdminRole>()
            .HasIndex(ar => new
            {
                ar.AdminId,
                ar.RoleId,
                ar.TenantId,
            })
            .IsUnique();

        // RolePermission composite index
        modelBuilder
            .Entity<RolePermission>()
            .HasIndex(rp => new { rp.RoleId, rp.PermissionId })
            .IsUnique();

        // AuditLog indexes for efficient querying
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.Timestamp);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.UserId);
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.EventType);
        modelBuilder.Entity<AuditLog>().HasIndex(a => new { a.Endpoint, a.Timestamp });
        modelBuilder.Entity<AuditLog>().HasIndex(a => a.CorrelationId);

        // UserNotification indexes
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

        // NotificationPreference indexes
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

        // TenantMenuOverride composite unique index
        modelBuilder
            .Entity<TenantMenuOverride>()
            .HasIndex(o => new
            {
                o.MenuItemId,
                o.TenantId,
                o.AdminId,
            })
            .IsUnique();

        // TenantMenuOverride scope index for efficient override resolution
        modelBuilder.Entity<TenantMenuOverride>().HasIndex(o => o.Scope);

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
                )
                .HasColumnType("nvarchar(max)");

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
