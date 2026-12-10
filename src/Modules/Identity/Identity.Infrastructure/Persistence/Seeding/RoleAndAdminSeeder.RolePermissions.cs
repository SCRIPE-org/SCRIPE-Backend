using Core.Application.Authorization;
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

        var activePermIds = allPermissions.Select(p => p.Id).ToHashSet();

        // Load all RolePermissions (including soft-deleted for safe restoration / pruning)
        var existingLinks = await context
            .Set<RolePermission>()
            .IgnoreQueryFilters()
            .Where(rp => rp.RoleId == roleId)
            .ToListAsync(ct);

        var existingByPermId = new Dictionary<Guid, RolePermission>();
        var staleLinks = new List<RolePermission>();
        var restoredCount = 0;

        foreach (var link in existingLinks)
        {
            if (!activePermIds.Contains(link.PermissionId))
            {
                if (!link.IsDeleted)
                {
                    staleLinks.Add(link);
                }
                continue;
            }

            if (existingByPermId.TryAdd(link.PermissionId, link))
            {
                if (link.IsDeleted || !link.IsActive || string.IsNullOrWhiteSpace(link.RecordScope))
                {
                    link.IsDeleted = false;
                    link.DeletedAt = null;
                    link.IsActive = true;
                    link.RecordScope ??= RecordScopeNames.TenantAll;
                    link.ModifiedAt = DateTime.UtcNow;
                    restoredCount++;
                }
            }
        }

        if (staleLinks.Count > 0)
        {
            context.Set<RolePermission>().RemoveRange(staleLinks);
        }

        // Build list of new assignments
        var newAssignments = new List<RolePermission>();
        foreach (var perm in allPermissions)
        {
            if (!existingByPermId.ContainsKey(perm.Id))
            {
                newAssignments.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = roleId,
                        PermissionId = perm.Id,
                        RestrictedFieldsJson = "[]",
                        ScopeOverride = "all_tenants",
                        RecordScope = RecordScopeNames.TenantAll,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    }
                );
            }
        }

        if (newAssignments.Count > 0)
        {
            await context.Set<RolePermission>().AddRangeAsync(newAssignments, ct);
        }

        if (newAssignments.Count > 0 || restoredCount > 0 || staleLinks.Count > 0)
        {
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            logger.LogInformation(
                "Synced SYSTEM_SUPER_ADMIN permissions: {Added} added, {Restored} restored, {Pruned} pruned",
                newAssignments.Count,
                restoredCount,
                staleLinks.Count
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
                            RecordScope = role.IsTenantSuperAdmin
                                ? RecordScopeNames.TenantAll
                                : null,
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
