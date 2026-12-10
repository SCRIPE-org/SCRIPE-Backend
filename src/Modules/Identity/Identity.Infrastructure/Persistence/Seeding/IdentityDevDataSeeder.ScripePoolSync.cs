using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Active permission-pool synchronization (<c>TenantPermission</c> and <c>T_SCRIPE_SA</c>
/// <c>RolePermission</c>) enforcing <c>389</c>-permission isolation for <c>SCRIPE</c>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SyncScripeTenantPermissionsAndSuperRoleAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        Guid superRoleId,
        Guid assignedByAdminId,
        List<Permission> tenantEligiblePerms,
        HashSet<Guid> disallowedPermIds,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        if (tenantEligiblePerms.Count == 0 && disallowedPermIds.Count == 0)
            return;

        if (disallowedPermIds.Count > 0)
        {
            var staleTenantPerms = await context
                .TenantPermissions.IgnoreQueryFilters()
                .Where(tp =>
                    tp.TenantId == scripeTenantId && disallowedPermIds.Contains(tp.PermissionId)
                )
                .ToListAsync(ct);
            if (staleTenantPerms.Count > 0)
            {
                context.TenantPermissions.RemoveRange(staleTenantPerms);
                await context.SaveChangesAsync(ct);
            }
        }

        var existingTenantPerms = await context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tp.TenantId == scripeTenantId)
            .ToListAsync(ct);
        var existingTenantByPermId = existingTenantPerms.ToDictionary(tp => tp.PermissionId);
        var missingTenantPerms = new List<TenantPermission>();
        var reactivatedTenantPerms = false;

        foreach (var perm in tenantEligiblePerms)
        {
            if (!existingTenantByPermId.TryGetValue(perm.Id, out var tp))
            {
                missingTenantPerms.Add(
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = scripeTenantId,
                        PermissionId = perm.Id,
                        AssignedBy = assignedByAdminId,
                        AssignedAt = utcNow,
                        CreatedAt = utcNow,
                        IsDeleted = false,
                    }
                );
            }
            else if (tp.IsDeleted)
            {
                tp.IsDeleted = false;
                tp.DeletedAt = null;
                reactivatedTenantPerms = true;
            }
        }

        if (missingTenantPerms.Count > 0 || reactivatedTenantPerms)
        {
            if (missingTenantPerms.Count > 0)
                await context.TenantPermissions.AddRangeAsync(missingTenantPerms, ct);
            await context.SaveChangesAsync(ct);
        }

        var existingRolePerms = await context
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == superRoleId)
            .ToListAsync(ct);

        var staleRolePerms = existingRolePerms
            .Where(rp => disallowedPermIds.Contains(rp.PermissionId))
            .ToList();
        var existingRoleByPermId = existingRolePerms.ToDictionary(rp => rp.PermissionId);
        var missingRolePerms = new List<RolePermission>();
        var rolePermUpdated = false;

        foreach (var perm in tenantEligiblePerms)
        {
            if (!existingRoleByPermId.TryGetValue(perm.Id, out var rp))
            {
                missingRolePerms.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = superRoleId,
                        PermissionId = perm.Id,
                        ScopeOverride = "hierarchy",
                        RecordScope = "tenant_all",
                        RestrictedFieldsJson = "[]",
                        IsActive = true,
                        IsDeleted = false,
                        CreatedAt = utcNow,
                    }
                );
            }
            else if (
                rp.IsDeleted
                || !rp.IsActive
                || rp.ScopeOverride != "hierarchy"
                || !string.Equals(rp.RecordScope, "tenant_all", StringComparison.OrdinalIgnoreCase)
                || rp.RestrictedFieldsJson != "[]"
            )
            {
                rp.ScopeOverride = "hierarchy";
                rp.RecordScope = "tenant_all";
                rp.RestrictedFieldsJson = "[]";
                rp.IsActive = true;
                rp.IsDeleted = false;
                rp.DeletedAt = null;
                rolePermUpdated = true;
            }
        }

        if (staleRolePerms.Count == 0 && missingRolePerms.Count == 0 && !rolePermUpdated)
            return;

        var isInMemory =
            context.Database.ProviderName?.EndsWith("InMemory", StringComparison.OrdinalIgnoreCase)
            == true;
        var isLocked = await context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.Id == superRoleId)
            .Select(r => r.IsPermissionLocked)
            .FirstAsync(ct);

        if (isLocked)
        {
            await SetScripeRoleLockAsync(context, superRoleId, false, isInMemory, ct);
        }

        if (staleRolePerms.Count > 0)
            context.RolePermissions.RemoveRange(staleRolePerms);
        if (missingRolePerms.Count > 0)
            await context.RolePermissions.AddRangeAsync(missingRolePerms, ct);

        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        if (isLocked)
        {
            await SetScripeRoleLockAsync(context, superRoleId, true, isInMemory, ct);
        }
    }
}
