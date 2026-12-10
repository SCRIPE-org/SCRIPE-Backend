using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Per-role permission synchronization and lock toggle helpers for <see cref="IdentityDevDataSeeder"/>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<int> SyncSingleScripeRolePermissionsAsync(
        IdentityDbContext context,
        Role role,
        Dictionary<Guid, (string Scope, string FlsJson, string? RecordScope)> desiredByPermId,
        HashSet<Guid> disallowedPermIds,
        bool hasFullCatalog,
        bool isInMemory,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var existingRows = await context
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == role.Id)
            .ToListAsync(ct);

        var staleRows = existingRows
            .Where(rp =>
                disallowedPermIds.Contains(rp.PermissionId)
                || (hasFullCatalog && !desiredByPermId.ContainsKey(rp.PermissionId))
            )
            .ToList();

        var existingByPermId = existingRows.ToDictionary(rp => rp.PermissionId);
        var toAdd = new List<RolePermission>();
        var updatedCount = 0;

        foreach (var (permId, (scope, flsJson, recordScope)) in desiredByPermId)
        {
            if (!existingByPermId.TryGetValue(permId, out var rp))
            {
                toAdd.Add(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = role.Id,
                        PermissionId = permId,
                        ScopeOverride = scope,
                        RecordScope = recordScope,
                        RestrictedFieldsJson = flsJson,
                        IsActive = true,
                        IsDeleted = false,
                        CreatedAt = utcNow.AddMonths(-6),
                    }
                );
            }
            else if (
                rp.IsDeleted
                || !rp.IsActive
                || !string.Equals(rp.ScopeOverride, scope, StringComparison.Ordinal)
                || !string.Equals(rp.RecordScope, recordScope, StringComparison.Ordinal)
                || !string.Equals(rp.RestrictedFieldsJson, flsJson, StringComparison.Ordinal)
            )
            {
                rp.ScopeOverride = scope;
                rp.RecordScope = recordScope;
                rp.RestrictedFieldsJson = flsJson;
                rp.IsActive = true;
                rp.IsDeleted = false;
                rp.DeletedAt = null;
                updatedCount++;
            }
        }

        if (staleRows.Count == 0 && toAdd.Count == 0 && updatedCount == 0)
            return 0;

        var wasLocked = role.IsPermissionLocked;
        if (wasLocked)
        {
            await SetScripeRoleLockAsync(context, role.Id, false, isInMemory, ct);
        }

        if (staleRows.Count > 0)
        {
            context.RolePermissions.RemoveRange(staleRows);
        }

        if (toAdd.Count > 0)
        {
            await context.RolePermissions.AddRangeAsync(toAdd, ct);
        }

        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        if (wasLocked)
        {
            await SetScripeRoleLockAsync(context, role.Id, true, isInMemory, ct);
        }

        return staleRows.Count + toAdd.Count + updatedCount;
    }

    private static async Task SetScripeRoleLockAsync(
        IdentityDbContext context,
        Guid roleId,
        bool locked,
        bool isInMemory,
        CancellationToken ct
    )
    {
        if (isInMemory)
        {
            var tracked = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.Id == roleId, ct);
            if (tracked != null)
            {
                tracked.IsPermissionLocked = locked;
                await context.SaveChangesAsync(ct);
            }
        }
        else
        {
            await context
                .Roles.IgnoreQueryFilters()
                .Where(r => r.Id == roleId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsPermissionLocked, locked), ct);
        }
    }
}
