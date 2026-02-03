using Core.Infrastructure.BackgroundJobs;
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
/// </summary>
public class HardDeleteCleanupJob : RecurringJobBase
{
    private readonly Identity.Infrastructure.Persistence.IdentityDbContext _context;
    private readonly HardDeleteCleanupOptions _options;

    public HardDeleteCleanupJob(
        Identity.Infrastructure.Persistence.IdentityDbContext context,
        IOptions<HardDeleteCleanupOptions> options,
        ILogger<HardDeleteCleanupJob> logger
    ) : base(logger)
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

        // Delete AdminRoles first (junction table)
        var adminRolesDeleted = await CleanupAdminRolesAsync(cutoffDate, ct);
        totalDeleted += adminRolesDeleted;

        // Delete RolePermissions (junction table)
        var rolePermissionsDeleted = await CleanupRolePermissionsAsync(cutoffDate, ct);
        totalDeleted += rolePermissionsDeleted;

        // Delete TenantPermissions (junction table)
        var tenantPermissionsDeleted = await CleanupTenantPermissionsAsync(cutoffDate, ct);
        totalDeleted += tenantPermissionsDeleted;

        // Delete Admins
        var adminsDeleted = await CleanupAdminsAsync(cutoffDate, ct);
        totalDeleted += adminsDeleted;

        // Delete Roles
        var rolesDeleted = await CleanupRolesAsync(cutoffDate, ct);
        totalDeleted += rolesDeleted;

        // Delete Tenants (last due to FK constraints)
        var tenantsDeleted = await CleanupTenantsAsync(cutoffDate, ct);
        totalDeleted += tenantsDeleted;

        Logger.LogInformation(
            "Cleanup complete. Total records deleted: {Total} (AdminRoles: {AR}, RolePermissions: {RP}, " +
            "TenantPermissions: {TP}, Admins: {A}, Roles: {R}, Tenants: {T})",
            totalDeleted, adminRolesDeleted, rolePermissionsDeleted, tenantPermissionsDeleted,
            adminsDeleted, rolesDeleted, tenantsDeleted
        );
    }

    private async Task<int> CleanupAdminRolesAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete AdminRoles where the associated Admin is soft-deleted
        return await _context.AdminRoles
            .Where(ar => ar.Admin != null && ar.Admin.IsDeleted && ar.Admin.DeletedAt < cutoffDate)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupRolePermissionsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete RolePermissions where the associated Role is soft-deleted
        return await _context.Set<Identity.Domain.Entities.RolePermission>()
            .Where(rp => rp.Role != null && rp.Role.IsDeleted && rp.Role.DeletedAt < cutoffDate)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupTenantPermissionsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Delete TenantPermissions where the associated Tenant is soft-deleted
        return await _context.Set<Identity.Domain.Entities.TenantPermission>()
            .Where(tp => tp.Tenant != null && tp.Tenant.IsDeleted && tp.Tenant.DeletedAt < cutoffDate)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupAdminsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        return await _context.Admins
            .Where(a => a.IsDeleted && a.DeletedAt < cutoffDate)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupRolesAsync(DateTime cutoffDate, CancellationToken ct)
    {
        return await _context.Roles
            .Where(r => r.IsDeleted && r.DeletedAt < cutoffDate)
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    private async Task<int> CleanupTenantsAsync(DateTime cutoffDate, CancellationToken ct)
    {
        // Clean up tenants with no children first (bottom-up)
        return await _context.Tenants
            .Where(t => t.IsDeleted && t.DeletedAt < cutoffDate)
            .Where(t => !t.ChildTenants.Any(c => !c.IsDeleted)) // No active children
            .Take(_options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }
}
