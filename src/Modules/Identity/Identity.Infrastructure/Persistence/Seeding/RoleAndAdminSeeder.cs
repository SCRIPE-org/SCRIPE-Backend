using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Smart role and admin seeder — self-healing on every startup.
/// • Ensures SYSTEM_SUPER_ADMIN role exists (re-creates if deleted)
/// • Ensures SYSTEM_DEFAULT role exists (re-creates if deleted)
/// • Ensures 'superadmin' user exists (re-creates if deleted)
/// • Ensures super admin role has ALL permissions assigned
///
/// Uses ChangeTracker.Clear() between phases to avoid Oracle EF Core concurrency
/// issues with ValueGeneratedOnAdd GUIDs.
/// </summary>
public static partial class RoleAndAdminSeeder
{
    /// <summary>
    /// Synchronizes default system roles, tenant super-admin permissions, default admin user,
    /// and tenant domain registrations.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="passwordHasher">The password hasher used when provisioning the default admin.</param>
    /// <param name="allPermissions">All synchronized permissions across modules.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <param name="permissionProviders">Optional module permission providers for tenant super-admin filtering.</param>
    /// <param name="configuration">Optional configuration for initial admin credentials.</param>
    /// <param name="hostEnvironment">Optional host environment metadata.</param>
    /// <returns>A task representing the asynchronous role and admin synchronization operation.</returns>
    public static async Task SyncAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct,
        IEnumerable<Core.Application.Abstractions.Seeding.IModulePermissionProvider>? permissionProviders =
            null,
        Microsoft.Extensions.Configuration.IConfiguration? configuration = null,
        IHostEnvironment? hostEnvironment = null
    )
    {
        // ═══════════════════════════════════════════════════
        //  1. Ensure SYSTEM_SUPER_ADMIN role
        // ═══════════════════════════════════════════════════
        var superAdminRoleId = await EnsureSuperAdminRoleAsync(context, logger, ct);

        // ═══════════════════════════════════════════════════
        //  2. Sync permissions on SYSTEM_SUPER_ADMIN role
        // ═══════════════════════════════════════════════════
        await SyncRolePermissionsAsync(context, superAdminRoleId, allPermissions, logger, ct);

        // ═══════════════════════════════════════════════════
        //  2b. Sync tenant permissions & tenant super admin roles
        // ═══════════════════════════════════════════════════
        await SyncTenantSuperAdminRolesAsync(context, allPermissions, logger, ct);

        // ═══════════════════════════════════════════════════
        //  2c. Ensure auto subdomains for all tenants (self-healing)
        // ═══════════════════════════════════════════════════
        await EnsureTenantDomainsAsync(context, logger, ct);

        // ═══════════════════════════════════════════════════
        //  3. Ensure SYSTEM_DEFAULT role
        // ═══════════════════════════════════════════════════
        await EnsureDefaultRoleAsync(context, logger, ct);

        // ═══════════════════════════════════════════════════
        //  3b. Sync default role grants declared on PermissionDefinitions
        // ═══════════════════════════════════════════════════
        if (permissionProviders is not null)
        {
            await SyncDefaultRoleGrantsAsync(
                context,
                allPermissions,
                permissionProviders,
                logger,
                ct
            );
        }

        // ═══════════════════════════════════════════════════
        //  4. Ensure 'superadmin' user + role assignment
        // ═══════════════════════════════════════════════════
        await EnsureSuperAdminUserAsync(
            context,
            passwordHasher,
            superAdminRoleId,
            logger,
            ct,
            configuration,
            hostEnvironment
        );

        logger.LogDebug("Role and admin sync complete");
    }

    private static async Task<Guid> EnsureSuperAdminRoleAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var role = await context
            .Roles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", ct);

        if (role != null)
            return role.Id;

        logger.LogWarning("SYSTEM_SUPER_ADMIN role missing — recreating...");

        var newRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "System Super Admin",
            NameAr = "مدير النظام الأعلى",
            Code = "SYSTEM_SUPER_ADMIN",
            DescriptionEn = "Full system access - highest privilege",
            DescriptionAr = "وصول كامل للنظام - الصلاحية الأعلى",
            IsSystem = true,
            IsDeletable = false,
            IsPermissionLocked = false,
            IsActive = true,
            Priority = 0,
            TenantId = null,
            CreatedAt = DateTime.UtcNow,
        };
        await context.Roles.AddAsync(newRole, ct);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        logger.LogInformation("SYSTEM_SUPER_ADMIN role recreated (Id={Id})", newRole.Id);
        return newRole.Id;
    }

    private static async Task EnsureDefaultRoleAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var exists = await context
            .Roles.AsNoTracking()
            .AnyAsync(r => r.Code == "SYSTEM_DEFAULT", ct);

        if (exists)
            return;

        logger.LogWarning("SYSTEM_DEFAULT role missing — recreating...");

        var defaultRole = new Role
        {
            Id = Guid.NewGuid(),
            NameEn = "System Default",
            NameAr = "الافتراضي للنظام",
            Code = "SYSTEM_DEFAULT",
            DescriptionEn = "Default system role with no permissions",
            DescriptionAr = "الصلاحية الافتراضية للنظام",
            IsSystem = true,
            IsDeletable = false,
            IsDefaultRole = true,
            IsActive = true,
            Priority = 999,
            TenantId = null,
            CreatedAt = DateTime.UtcNow,
        };
        await context.Roles.AddAsync(defaultRole, ct);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        logger.LogInformation("SYSTEM_DEFAULT role recreated (Id={Id})", defaultRole.Id);
    }
}
