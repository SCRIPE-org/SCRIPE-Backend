using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Tenant super-admin role permission synchronization honoring edition entitlements.
/// </summary>
public static partial class RoleAndAdminSeeder
{
    private static async Task SyncTenantSuperAdminRolesAsync(
        IdentityDbContext context,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantSuperAdminRoles = await context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.IsTenantSuperAdmin && r.TenantId != null && !r.IsDeleted)
            .ToListAsync(ct);

        if (tenantSuperAdminRoles.Count == 0)
            return;

        var nonPlatformPermissions = allPermissions.Where(p => !p.PlatformOnly).ToList();

        foreach (var role in tenantSuperAdminRoles)
        {
            var tenantId = role.TenantId!.Value;

            // 1. Ensure tenant has permissions in TenantPermission pool
            var existingTenantPermIds = await context
                .Set<TenantPermission>()
                .IgnoreQueryFilters()
                .Where(tp => tp.TenantId == tenantId && !tp.IsDeleted)
                .Select(tp => tp.PermissionId)
                .ToHashSetAsync(ct);

            var newTenantPerms = new List<TenantPermission>();
            foreach (var perm in nonPlatformPermissions)
            {
                if (!existingTenantPermIds.Contains(perm.Id))
                {
                    newTenantPerms.Add(
                        new TenantPermission
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            PermissionId = perm.Id,
                            AssignedBy = role.Id,
                            AssignedAt = DateTime.UtcNow,
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false,
                        }
                    );
                }
            }

            if (newTenantPerms.Count > 0)
            {
                await context.Set<TenantPermission>().AddRangeAsync(newTenantPerms, ct);
                await context.SaveChangesAsync(ct);
                context.ChangeTracker.Clear();
            }

            var isInMemory =
                context.Database.ProviderName?.EndsWith(
                    "InMemory",
                    StringComparison.OrdinalIgnoreCase
                ) == true;
            var isLocked = role.IsPermissionLocked;
            if (isLocked)
            {
                if (isInMemory)
                {
                    role.IsPermissionLocked = false;
                    await context.SaveChangesAsync(ct);
                }
                else
                {
                    await context
                        .Roles.IgnoreQueryFilters()
                        .Where(r => r.Id == role.Id)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(r => r.IsPermissionLocked, false),
                            ct
                        );
                }
            }

            var existingRolePermIds = await context
                .Set<RolePermission>()
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id && !rp.IsDeleted)
                .Select(rp => rp.PermissionId)
                .ToHashSetAsync(ct);

            var newRolePerms = new List<RolePermission>();
            foreach (var perm in nonPlatformPermissions)
            {
                if (!existingRolePermIds.Contains(perm.Id))
                {
                    newRolePerms.Add(
                        new RolePermission
                        {
                            Id = Guid.NewGuid(),
                            RoleId = role.Id,
                            PermissionId = perm.Id,
                            ScopeOverride = "hierarchy",
                            RestrictedFieldsJson = "[]",
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false,
                        }
                    );
                }
            }

            if (newRolePerms.Count > 0)
            {
                await context.Set<RolePermission>().AddRangeAsync(newRolePerms, ct);
                await context.SaveChangesAsync(ct);
                context.ChangeTracker.Clear();

                logger.LogInformation(
                    "Synced {Count} new permission(s) to Tenant Super Admin role '{RoleCode}' for Tenant {TenantId}",
                    newRolePerms.Count,
                    role.Code,
                    tenantId
                );
            }

            if (isLocked)
            {
                if (isInMemory)
                {
                    role.IsPermissionLocked = true;
                    await context.SaveChangesAsync(ct);
                }
                else
                {
                    await context
                        .Roles.IgnoreQueryFilters()
                        .Where(r => r.Id == role.Id)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(r => r.IsPermissionLocked, true),
                            ct
                        );
                }
            }
        }
    }
}
