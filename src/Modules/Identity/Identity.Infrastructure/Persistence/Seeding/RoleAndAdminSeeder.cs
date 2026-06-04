using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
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
public static class RoleAndAdminSeeder
{
    public static async Task SyncAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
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
        //  3. Ensure SYSTEM_DEFAULT role
        // ═══════════════════════════════════════════════════
        await EnsureDefaultRoleAsync(context, logger, ct);

        // ═══════════════════════════════════════════════════
        //  4. Ensure 'superadmin' user + role assignment
        // ═══════════════════════════════════════════════════
        await EnsureSuperAdminUserAsync(context, passwordHasher, superAdminRoleId, logger, ct);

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

    private static async Task SyncRolePermissionsAsync(
        IdentityDbContext context,
        Guid roleId,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Check if role is locked — temporarily unlock if needed
        var isLocked = await context
            .Roles.Where(r => r.Id == roleId)
            .Select(r => r.IsPermissionLocked)
            .FirstAsync(ct);

        if (isLocked)
        {
            await context
                .Roles.Where(r => r.Id == roleId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, false), ct);
        }

        // Get existing permission IDs for this role
        var existingPermIds = await context
            .Set<RolePermission>()
            .Where(rp => rp.RoleId == roleId)
            .Select(rp => rp.PermissionId)
            .ToHashSetAsync(ct);

        // Build list of new assignments
        var newAssignments = new List<RolePermission>();
        foreach (var perm in allPermissions)
        {
            if (!existingPermIds.Contains(perm.Id))
            {
                newAssignments.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = roleId,
                        PermissionId = perm.Id,
                        RestrictedFieldsJson = "[]",
                        ScopeOverride = "all_tenants",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    }
                );
            }
        }

        if (newAssignments.Count > 0)
        {
            await context.Set<RolePermission>().AddRangeAsync(newAssignments, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation(
                "Assigned {Count} new permission(s) to SYSTEM_SUPER_ADMIN role",
                newAssignments.Count
            );
        }

        // Re-lock the role
        await context
            .Roles.Where(r => r.Id == roleId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, true), ct);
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

    private static async Task EnsureSuperAdminUserAsync(
        IdentityDbContext context,
        IPasswordHasher passwordHasher,
        Guid superAdminRoleId,
        ILogger logger,
        CancellationToken ct
    )
    {
        var admin = await context
            .Admins.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Username == "superadmin", ct);

        Guid adminId;

        if (admin == null)
        {
            logger.LogWarning("Super admin user 'superadmin' missing — recreating...");

            var newAdmin = new Admin
            {
                Id = Guid.NewGuid(),
                Username = "superadmin",
                PasswordHash = passwordHasher.Hash("P@ssw0rd"),
                FirstName = "Super",
                LastName = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                TenantId = null,
                IsSuperAdmin = true,
                IsProtected = true,
                Email = "seif.moustafa516@gmail.com",
                PhoneNumber = "+201555186702",
                IsAccountActivated = true,
            };
            await context.Admins.AddAsync(newAdmin, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            adminId = newAdmin.Id;
            logger.LogInformation("Super admin user recreated (Id={Id})", adminId);
        }
        else
        {
            adminId = admin.Id;
        }

        // Ensure admin has the SYSTEM_SUPER_ADMIN role
        var hasRole = await context
            .Set<AdminRole>()
            .AsNoTracking()
            .AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == superAdminRoleId, ct);

        if (!hasRole)
        {
            logger.LogWarning("Super admin missing SYSTEM_SUPER_ADMIN role assignment — fixing...");

            await context
                .Set<AdminRole>()
                .AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminId,
                        RoleId = superAdminRoleId,
                        InheritToChildren = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    },
                    ct
                );
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation("Role assignment fixed for super admin");
        }
    }
}
