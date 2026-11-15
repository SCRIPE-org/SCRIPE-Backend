using Core.Domain.Entities;
using Core.Infrastructure.BackgroundJobs;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Identity-specific soft-delete cleanup job.
///
/// Extends the generic SoftDeleteCleanupJob with Identity-specific behavior:
///   1. PreCleanup: Unlocks Oracle guardian flags on soft-deleted roles and admins
///   2. Custom FK order: Ensures junction tables are deleted before principals
///
/// All configuration is shared via SoftDeleteCleanupOptions ("BackgroundJobs:SoftDeleteCleanup").
/// Runs daily at 3:00 AM by default.
/// </summary>
[JobOwnership("Identity")]
public class IdentitySoftDeleteCleanupJob : SoftDeleteCleanupJob<IdentityDbContext>
{
    /// <summary>
    /// Initializes a new instance of <see cref="IdentitySoftDeleteCleanupJob"/>.
    /// </summary>
    public IdentitySoftDeleteCleanupJob(
        IdentityDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<IdentitySoftDeleteCleanupJob> logger
    )
        : base(context, options, logger) { }

    /// <inheritdoc />
    public override string JobId => "identity-soft-delete-cleanup";

    /// <summary>
    /// Clears guardian protection flags on soft-deleted roles and admins past the cutoff date.
    /// This ensures Oracle triggers won't block the subsequent hard-delete operations.
    /// Acts as a safety net for entities soft-deleted before protection flag clearing was implemented.
    /// </summary>
    protected override async Task PreCleanupAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // IgnoreQueryFilters on both: Role and Admin have TenantId, and this job runs with no
        // HttpContext, so the tenant global filter would otherwise only match TenantId == null
        // rows — leaving every real tenant's soft-deleted roles/admins permanently locked
        // (guardian flags never cleared) instead of unlocked for the subsequent hard-delete.

        // Unlock soft-deleted roles: clear IsPermissionLocked, IsDeletable, IsTenantSuperAdmin, IsDefaultRole
        var rolesUnlocked = await Context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsDeleted && r.DeletedAt < cutoffDate)
            .Where(r =>
                r.IsPermissionLocked || !r.IsDeletable || r.IsTenantSuperAdmin || r.IsDefaultRole
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(r => r.IsPermissionLocked, false)
                        .SetProperty(r => r.IsDeletable, true)
                        .SetProperty(r => r.IsTenantSuperAdmin, false)
                        .SetProperty(r => r.IsDefaultRole, false),
                ct
            );

        // Unlock soft-deleted admins: clear IsProtected, IsLastSuperAdminInTenant
        var adminsUnlocked = await Context
            .Admins.IgnoreQueryFilters()
            .Where(a => a.IsDeleted && a.DeletedAt < cutoffDate)
            .Where(a => a.IsProtected || a.IsLastSuperAdminInTenant)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.IsProtected, false)
                        .SetProperty(a => a.IsLastSuperAdminInTenant, false),
                ct
            );

        if (rolesUnlocked > 0 || adminsUnlocked > 0)
        {
            Logger.LogInformation(
                "Unlocked guardian flags on {Roles} roles and {Admins} admins for hard-delete",
                rolesUnlocked,
                adminsUnlocked
            );
        }

        // NOTE: Tenant hard-delete is handled in PostCleanupAsync (after all FK children
        // like AdminRoles, Roles, Admins, etc. have been cleaned by the main loop).
    }

    /// <summary>
    /// Runs AFTER the main entity cleanup loop completes.
    /// Handles Tenant hard-delete here because Tenants have FK children (AdminRoles, Roles, etc.)
    /// that must be deleted first by the main cleanup loop (GetCustomCleanupOrder).
    /// Deletes leaf-first to handle the self-referencing ParentTenantId FK.
    /// </summary>
    protected override async Task PostCleanupAsync(int totalDeleted, CancellationToken ct)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-Options.RetentionDays);
        var totalTenantsDeleted = 0;
        var maxIterations = 20; // Safety limit for deep hierarchies

        for (var i = 0; i < maxIterations; i++)
        {
            // Delete only soft-deleted tenants that have NO child tenants (leaf nodes)
            var deleted = await Context
                .Tenants.Where(t => t.IsDeleted && t.DeletedAt < cutoffDate)
                .Where(t => !Context.Tenants.Any(child => child.ParentTenantId == t.Id))
                .OrderBy(t => t.DeletedAt)
                .Take(Options.BatchSize)
                .ExecuteDeleteAsync(ct);

            if (deleted == 0)
                break; // No more leaf tenants to delete

            totalTenantsDeleted += deleted;
        }

        if (totalTenantsDeleted > 0)
        {
            Logger.LogInformation(
                "[{JobId}] Post-cleaned {Count} Tenant records (leaf-first to avoid FK violation)",
                JobId,
                totalTenantsDeleted
            );
        }
    }

    /// <summary>
    /// Identity-specific FK-safe deletion order.
    /// Junction tables → dependent records → main entities.
    /// Tenants are handled separately in PostCleanupAsync (leaf-first for self-referencing FK).
    /// </summary>
    protected override List<Type>? GetCustomCleanupOrder() =>
        [
            // 1. Junction tables (no dependents, safe to delete first)
            typeof(AdminRole), // Junction: Admin ↔ Role
            typeof(RolePermission), // Junction: Role ↔ Permission
            typeof(TenantPermission), // Junction: Tenant ↔ Permission
            typeof(RoleMenuItem), // Junction: Role ↔ MenuItem
            // 2. Dependent records (FK to principals)
            typeof(TenantMenuOverride), // FK → Tenant, Admin, MenuItem
            typeof(TenantSettings), // FK → Tenant (one-to-one)
            typeof(RefreshToken), // FK → Admin/User
            typeof(OtpCode), // FK → Admin/User
            typeof(WebhookSubscription), // FK → Tenant
            // 3. Main entities
            typeof(Admin), // FK → Tenant
            typeof(User), // FK → Tenant
            typeof(Role), // FK → Tenant
            // Tenant is NOT listed here — PostCleanupAsync handles it
            // leaf-first to avoid self-referencing FK (ParentTenantId)
        ];
}
