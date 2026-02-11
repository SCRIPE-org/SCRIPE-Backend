using Core.Infrastructure.BackgroundJobs;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Configuration for hard delete cleanup job.
/// </summary>
public class HardDeleteCleanupOptions
{
    public const string SectionName = "BackgroundJobs:HardDeleteCleanup";

    /// <summary>
    /// Number of days after soft delete before hard delete.
    /// Default: 30 days.
    /// </summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>
    /// Maximum records to delete per batch to avoid long transactions.
    /// Default: 1000.
    /// </summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>
    /// CRON expression for scheduling. Default: 3:00 AM daily.
    /// </summary>
    public string CronExpression { get; set; } = "0 3 * * *";

    /// <summary>
    /// Whether to enable this job. Default: true.
    /// </summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Background job that permanently deletes soft-deleted records older than retention period.
/// Runs daily at 3:00 AM by default.
/// Deletion order is FK-safe: junction tables → dependent records → main entities → tenants.
/// </summary>
public class HardDeleteCleanupJob : RecurringJobBase
{
    private readonly Identity.Infrastructure.Persistence.IdentityDbContext _context;
    private readonly HardDeleteCleanupOptions _options;

    public HardDeleteCleanupJob(
        Identity.Infrastructure.Persistence.IdentityDbContext context,
        IOptions<HardDeleteCleanupOptions> options,
        ILogger<HardDeleteCleanupJob> logger
    )
        : base(logger)
    {
        _context = context;
        _options = options.Value;
    }

    public override string JobId => "hard-delete-cleanup";

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-_options.RetentionDays);
        Logger.LogInformation("Cleaning up records deleted before {CutoffDate}", cutoffDate);

        var totalDeleted = 0;

        // Step 0: Unlock all soft-deleted roles & admins past cutoff so Oracle guardian triggers don't block
        await UnlockDeletedEntitiesAsync(cutoffDate, ct);

        // 1. Delete AdminRoles (junction table)
        var adminRolesDeleted = await CleanupAdminRolesAsync(cutoffDate, ct);
        totalDeleted += adminRolesDeleted;

        // 2. Delete RolePermissions (junction table)
        var rolePermissionsDeleted = await CleanupRolePermissionsAsync(cutoffDate, ct);
        totalDeleted += rolePermissionsDeleted;

        // 3. Delete TenantPermissions (junction table)
        var tenantPermissionsDeleted = await CleanupTenantPermissionsAsync(cutoffDate, ct);
        totalDeleted += tenantPermissionsDeleted;

        // 4. Delete RefreshTokens (dependent on Admin/User - must be before them)
        var refreshTokensDeleted = await CleanupRefreshTokensAsync(cutoffDate, ct);
        totalDeleted += refreshTokensDeleted;

        // 5. Delete OtpCodes (dependent on Admin/User - must be before them)
        var otpCodesDeleted = await CleanupOtpCodesAsync(cutoffDate, ct);
        totalDeleted += otpCodesDeleted;

        // 6. Delete Admins
        var adminsDeleted = await CleanupAdminsAsync(cutoffDate, ct);
        totalDeleted += adminsDeleted;

        // 7. Delete Users
        var usersDeleted = await CleanupUsersAsync(cutoffDate, ct);
        totalDeleted += usersDeleted;

        // 8. Delete Roles
        var rolesDeleted = await CleanupRolesAsync(cutoffDate, ct);
        totalDeleted += rolesDeleted;

        // 9. Delete Tenants (last due to FK constraints)
        var tenantsDeleted = await CleanupTenantsAsync(cutoffDate, ct);
        totalDeleted += tenantsDeleted;

        Logger.LogInformation(
            "Cleanup complete. Total records deleted: {Total} (AdminRoles: {AR}, RolePermissions: {RP}, "
                + "TenantPermissions: {TP}, RefreshTokens: {RT}, OtpCodes: {OC}, Admins: {A}, Users: {U}, Roles: {R}, Tenants: {T})",
            totalDeleted,
            adminRolesDeleted,
            rolePermissionsDeleted,
            tenantPermissionsDeleted,
            refreshTokensDeleted,
            otpCodesDeleted,
            adminsDeleted,
            usersDeleted,
            rolesDeleted,
            tenantsDeleted
        );
    }

    private async Task<int> CleanupAdminRolesAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete AdminRoles where the associated Admin is soft-deleted
        return await _context
            .AdminRoles.Where(ar =>
                ar.Admin != null && ar.Admin.IsDeleted && ar.Admin.DeletedAt < cutoffDate
            )
            .OrderBy(ar => ar.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupRolePermissionsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete RolePermissions where the associated Role is soft-deleted
        return await _context
            .Set<RolePermission>()
            .Where(rp => rp.Role != null && rp.Role.IsDeleted && rp.Role.DeletedAt < cutoffDate)
            .OrderBy(rp => rp.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupTenantPermissionsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete TenantPermissions where the associated Tenant is soft-deleted
        return await _context
            .Set<TenantPermission>()
            .Where(tp =>
                tp.Tenant != null && tp.Tenant.IsDeleted && tp.Tenant.DeletedAt < cutoffDate
            )
            .OrderBy(tp => tp.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupRefreshTokensAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete RefreshTokens where the associated Admin or User is soft-deleted
        return await _context
            .RefreshTokens.Where(rt =>
                (rt.Admin != null && rt.Admin.IsDeleted && rt.Admin.DeletedAt < cutoffDate)
                || (rt.User != null && rt.User.IsDeleted && rt.User.DeletedAt < cutoffDate)
            )
            .OrderBy(rt => rt.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupOtpCodesAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete OtpCodes where the associated Admin or User is soft-deleted
        return await _context
            .OtpCodes.Where(o =>
                (o.Admin != null && o.Admin.IsDeleted && o.Admin.DeletedAt < cutoffDate)
                || (o.User != null && o.User.IsDeleted && o.User.DeletedAt < cutoffDate)
            )
            .OrderBy(o => o.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupAdminsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        return await _context
            .Admins.Where(a => a.IsDeleted && a.DeletedAt < cutoffDate)
            .OrderBy(a => a.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupUsersAsync(DateTime cutoffDate, CancellationToken ct)
    {
        return await _context
            .Users.Where(u => u.IsDeleted && u.DeletedAt < cutoffDate)
            .OrderBy(u => u.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupRolesAsync(DateTime cutoffDate, CancellationToken ct)
    {
        return await _context
            .Roles.Where(r => r.IsDeleted && r.DeletedAt < cutoffDate)
            .OrderBy(r => r.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupTenantsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Clean up tenants with no children first (bottom-up)
        return await _context
            .Tenants.Where(t => t.IsDeleted && t.DeletedAt < cutoffDate)
            .Where(t => !t.ChildTenants.Any(c => !c.IsDeleted)) // No active children
            .OrderBy(t => t.Id)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Clears guardian protection flags on soft-deleted roles and admins past the cutoff date.
    /// This ensures Oracle triggers won't block the subsequent hard-delete operations.
    /// Acts as a safety net for entities soft-deleted before protection flag clearing was implemented.
    /// </summary>
    private async Task UnlockDeletedEntitiesAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Unlock soft-deleted roles: clear IsPermissionLocked, IsDeletable, IsTenantSuperAdmin, IsDefaultRole
        var rolesUnlocked = await _context
            .Roles.Where(r => r.IsDeleted && r.DeletedAt < cutoffDate)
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
        var adminsUnlocked = await _context
            .Admins.Where(a => a.IsDeleted && a.DeletedAt < cutoffDate)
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
    }
}
