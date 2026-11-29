using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// System super-admin and default role permission synchronization helpers.
/// </summary>
public static partial class RoleAndAdminSeeder
{
    private static async Task SyncRolePermissionsAsync(
        IdentityDbContext context,
        Guid roleId,
        List<Permission> allPermissions,
        ILogger logger,
        CancellationToken ct
    )
    {
        var isInMemory =
            context.Database.ProviderName?.EndsWith("InMemory", StringComparison.OrdinalIgnoreCase)
            == true;

        // Check if role is locked — temporarily unlock if needed
        var isLocked = await context
            .Roles.Where(r => r.Id == roleId)
            .Select(r => r.IsPermissionLocked)
            .FirstAsync(ct);

        if (isLocked)
        {
            if (isInMemory)
            {
                var role = await context.Roles.FirstOrDefaultAsync(r => r.Id == roleId, ct);
                if (role != null)
                {
                    role.IsPermissionLocked = false;
                    await context.SaveChangesAsync(ct);
                }
            }
            else
            {
                await context
                    .Roles.Where(r => r.Id == roleId)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, false), ct);
            }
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
        if (isInMemory)
        {
            var role = await context.Roles.FirstOrDefaultAsync(r => r.Id == roleId, ct);
            if (role != null)
            {
                role.IsPermissionLocked = true;
                await context.SaveChangesAsync(ct);
            }
        }
        else
        {
            await context
                .Roles.Where(r => r.Id == roleId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, true), ct);
        }
    }

    private static async Task SyncDefaultRoleGrantsAsync(
        IdentityDbContext context,
        List<Permission> allPermissions,
        IEnumerable<Core.Application.Abstractions.Seeding.IModulePermissionProvider> permissionProviders,
        ILogger logger,
        CancellationToken ct
    )
    {
        var definitionsWithRoles = permissionProviders
            .SelectMany(p => p.GetPermissions())
            .Where(d => d.DefaultRoles is { Count: > 0 })
            .ToList();

        if (definitionsWithRoles.Count == 0)
            return;

        var permissionByKey = allPermissions.ToDictionary(
            p => $"{p.Resource}.{p.Action}",
            StringComparer.OrdinalIgnoreCase
        );

        var roles = await context
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .ToListAsync(ct);

        var newAssignments = new List<RolePermission>();

        foreach (var def in definitionsWithRoles)
        {
            var key = $"{def.Resource}.{def.Action}";
            if (!permissionByKey.TryGetValue(key, out var permission))
                continue;

            var targetRoleNames = new HashSet<string>(
                def.DefaultRoles!,
                StringComparer.OrdinalIgnoreCase
            );

            var matchingRoles = roles
                .Where(r => targetRoleNames.Contains(r.Code) || targetRoleNames.Contains(r.NameEn))
                .ToList();

            foreach (var role in matchingRoles)
            {
                var exists = await context
                    .Set<RolePermission>()
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(
                        rp =>
                            rp.RoleId == role.Id
                            && rp.PermissionId == permission.Id
                            && !rp.IsDeleted,
                        ct
                    );

                if (!exists)
                {
                    newAssignments.Add(
                        new RolePermission
                        {
                            Id = Guid.NewGuid(),
                            RoleId = role.Id,
                            PermissionId = permission.Id,
                            RestrictedFieldsJson = "[]",
                            ScopeOverride = "own_tenant",
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow,
                            IsDeleted = false,
                        }
                    );
                }
            }
        }

        if (newAssignments.Count > 0)
        {
            await context.Set<RolePermission>().AddRangeAsync(newAssignments, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation(
                "Assigned {Count} default role permission grant(s) from module permission providers",
                newAssignments.Count
            );
        }
    }
}
