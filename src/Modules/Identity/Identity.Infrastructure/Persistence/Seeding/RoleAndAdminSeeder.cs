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
/// ⚠ Guardian triggers protect these at the DB level too, but this seeder
///   provides application-level recovery for edge cases.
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
        var superAdminRole = await context
            .Roles.Include(r => r.RolePermissions)
            .FirstOrDefaultAsync(r => r.Code == "SYSTEM_SUPER_ADMIN", ct);

        if (superAdminRole == null)
        {
            logger.LogWarning("SYSTEM_SUPER_ADMIN role missing — recreating...");

            superAdminRole = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = "System Super Admin",
                NameAr = "مدير النظام الأعلى",
                Code = "SYSTEM_SUPER_ADMIN",
                DescriptionEn = "Full system access - highest privilege",
                DescriptionAr = "وصول كامل للنظام - الصلاحية الأعلى",
                IsSystem = true,
                IsDeletable = false,
                IsPermissionLocked = false, // Must be UNLOCKED to add permissions
                IsActive = true,
                Priority = 0,
                TenantId = null,
                CreatedAt = DateTime.UtcNow,
            };
            await context.Roles.AddAsync(superAdminRole, ct);
            await context.SaveChangesAsync(ct);

            logger.LogInformation("SYSTEM_SUPER_ADMIN role recreated (Id={Id})", superAdminRole.Id);
        }

        // ═══════════════════════════════════════════════════
        //  2. Sync permissions on SYSTEM_SUPER_ADMIN role
        //     Every defined permission must be assigned
        // ═══════════════════════════════════════════════════
        var needsUnlock = superAdminRole.IsPermissionLocked;
        if (needsUnlock)
        {
            // Temporarily unlock to modify permissions
            superAdminRole.IsPermissionLocked = false;
            await context.SaveChangesAsync(ct);
        }

        var existingPermIds = superAdminRole
            .RolePermissions.Select(rp => rp.PermissionId)
            .ToHashSet();

        var newAssignments = 0;
        foreach (var perm in allPermissions)
        {
            if (!existingPermIds.Contains(perm.Id))
            {
                superAdminRole.RolePermissions.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = superAdminRole.Id,
                        PermissionId = perm.Id,
                        RestrictedFieldsJson = "[]",
                        ScopeOverride = "all_tenants",
                        IsActive = true,
                    }
                );
                newAssignments++;
            }
        }

        if (newAssignments > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Assigned {Count} new permission(s) to SYSTEM_SUPER_ADMIN role",
                newAssignments
            );
        }

        // Re-lock the role
        if (!superAdminRole.IsPermissionLocked)
        {
            superAdminRole.IsPermissionLocked = true;
            await context.SaveChangesAsync(ct);
        }

        // ═══════════════════════════════════════════════════
        //  3. Ensure SYSTEM_DEFAULT role
        // ═══════════════════════════════════════════════════
        var defaultRole = await context.Roles.FirstOrDefaultAsync(
            r => r.Code == "SYSTEM_DEFAULT",
            ct
        );

        if (defaultRole == null)
        {
            logger.LogWarning("SYSTEM_DEFAULT role missing — recreating...");

            defaultRole = new Role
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

            logger.LogInformation("SYSTEM_DEFAULT role recreated (Id={Id})", defaultRole.Id);
        }

        // ═══════════════════════════════════════════════════
        //  4. Ensure 'superadmin' user exists
        // ═══════════════════════════════════════════════════
        var superAdmin = await context
            .Admins.Include(a => a.AdminRoles)
            .FirstOrDefaultAsync(a => a.Username == "superadmin", ct);

        if (superAdmin == null)
        {
            logger.LogWarning("Super admin user 'superadmin' missing — recreating...");

            superAdmin = new Admin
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
            };
            await context.Admins.AddAsync(superAdmin, ct);
            await context.SaveChangesAsync(ct);

            logger.LogInformation("Super admin user recreated (Id={Id})", superAdmin.Id);
        }

        // ═══════════════════════════════════════════════════
        //  5. Ensure super admin has the SYSTEM_SUPER_ADMIN role
        // ═══════════════════════════════════════════════════
        var hasRole = superAdmin.AdminRoles.Any(ar => ar.RoleId == superAdminRole.Id);

        if (!hasRole)
        {
            logger.LogWarning("Super admin missing SYSTEM_SUPER_ADMIN role assignment — fixing...");

            superAdmin.AdminRoles.Add(
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = superAdmin.Id,
                    RoleId = superAdminRole.Id,
                    InheritToChildren = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await context.SaveChangesAsync(ct);

            logger.LogInformation("Role assignment fixed for super admin");
        }

        logger.LogDebug("Role and admin sync complete");
    }
}
