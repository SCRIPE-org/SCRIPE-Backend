using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.BackgroundJobs;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Identity-specific soft-delete cleanup job.
///
/// Extends the generic SoftDeleteCleanupJob with Identity-specific behavior:
///   1. PreCleanup: Unlocks guardian flags on soft-deleted commercial roles and admins
///   2. Custom FK order: Ensures junction tables are deleted before principals
///   3. Exclusion: Never unlocks or hard-deletes internal tenants or any of their child records
///
/// All configuration is shared via SoftDeleteCleanupOptions ("BackgroundJobs:SoftDeleteCleanup").
/// Runs daily at 3:00 AM by default.
/// </summary>
[JobOwnership("Identity")]
public partial class IdentitySoftDeleteCleanupJob : SoftDeleteCleanupJob<IdentityDbContext>
{
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="IdentitySoftDeleteCleanupJob"/>.
    /// </summary>
    public IdentitySoftDeleteCleanupJob(
        IdentityDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<IdentitySoftDeleteCleanupJob> logger,
        ITenantInfoResolver? tenantInfoResolver = null
    )
        : base(context, options, logger)
    {
        _tenantInfoResolver = tenantInfoResolver;
    }

    /// <inheritdoc />
    public override string JobId => "identity-soft-delete-cleanup";

    /// <summary>
    /// Clears guardian protection flags on soft-deleted commercial roles and admins past the cutoff date.
    /// This ensures Oracle triggers won't block the subsequent hard-delete operations.
    /// Never clears guardian flags on internal tenant roles or admins.
    /// </summary>
    protected override async Task PreCleanupAsync(DateTime cutoffDate, CancellationToken ct)
    {
        var internalIds = await GetInternalTenantIdArrayAsync(ct);

        // Unlock soft-deleted commercial roles only: clear IsPermissionLocked, IsDeletable, IsTenantSuperAdmin, IsDefaultRole
        var rolesUnlocked = await Context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsDeleted && r.DeletedAt < cutoffDate)
            .Where(r => !r.TenantId.HasValue || !internalIds.Contains(r.TenantId.Value))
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

        // Unlock soft-deleted commercial admins only: clear IsProtected, IsLastSuperAdminInTenant
        var adminsUnlocked = await Context
            .Admins.IgnoreQueryFilters()
            .Where(a => a.IsDeleted && a.DeletedAt < cutoffDate)
            .Where(a => !a.TenantId.HasValue || !internalIds.Contains(a.TenantId.Value))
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
    /// Deletes leaf-first to handle the self-referencing ParentTenantId FK, always excluding internal tenants.
    /// </summary>
    protected override async Task PostCleanupAsync(int totalDeleted, CancellationToken ct)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-Options.RetentionDays);
        var internalIds = await GetInternalTenantIdArrayAsync(ct);
        var totalTenantsDeleted = 0;
        var maxIterations = 20; // Safety limit for deep hierarchies

        for (var i = 0; i < maxIterations; i++)
        {
            // Delete only soft-deleted commercial tenants that have NO child tenants (leaf nodes)
            var deleted = await Context
                .Tenants.IgnoreQueryFilters()
                .Where(t =>
                    t.IsDeleted
                    && t.DeletedAt < cutoffDate
                    && t.Kind != TenantKind.Internal
                    && !internalIds.Contains(t.Id)
                )
                .Where(t =>
                    !Context.Tenants.IgnoreQueryFilters().Any(child => child.ParentTenantId == t.Id)
                )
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
            typeof(CustomerAccount), // FK → Tenant
            typeof(Role), // FK → Tenant
            // Tenant is NOT listed here — PostCleanupAsync handles it
            // leaf-first to avoid self-referencing FK (ParentTenantId)
        ];
}
