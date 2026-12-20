using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

public static partial class PermissionSeeder
{
    private sealed class PermissionSyncCounters
    {
        public int Inserted;
        public int Updated;
        public int Renamed;
        public int Retired;
        public bool HasChanges => Inserted > 0 || Updated > 0 || Renamed > 0 || Retired > 0;
    }

    private static bool TryFindOldPermission(
        IReadOnlyList<string> oldKeys,
        Dictionary<string, Permission> existingByKey,
        out Permission? match
    )
    {
        foreach (var oldKey in oldKeys)
        {
            if (existingByKey.TryGetValue(oldKey, out match) && match.IsSystem)
            {
                return true;
            }
        }

        match = null;
        return false;
    }

    private static bool ReconcileExistingPermission(
        Permission existing,
        PermissionDefinition def,
        int order,
        DateTime now
    )
    {
        var changed = false;

        if (!existing.IsSystem)
        {
            existing.IsSystem = true;
            changed = true;
        }
        if (existing.DescriptionEn != def.DescriptionEn)
        {
            existing.DescriptionEn = def.DescriptionEn;
            changed = true;
        }
        if (existing.DescriptionAr != def.DescriptionAr)
        {
            existing.DescriptionAr = def.DescriptionAr;
            changed = true;
        }
        if (existing.NameEn != def.NameEn)
        {
            existing.NameEn = def.NameEn;
            changed = true;
        }
        if (existing.NameAr != def.NameAr)
        {
            existing.NameAr = def.NameAr;
            changed = true;
        }
        if (existing.Category != def.Category)
        {
            existing.Category = def.Category;
            changed = true;
        }
        if (existing.RequiredModule != def.RequiredModule)
        {
            existing.RequiredModule = def.RequiredModule;
            changed = true;
        }
        if (existing.RequiredFeature != def.RequiredFeature)
        {
            existing.RequiredFeature = def.RequiredFeature;
            changed = true;
        }
        if (existing.PlatformOnly != def.PlatformOnly)
        {
            existing.PlatformOnly = def.PlatformOnly;
            changed = true;
        }
        if (existing.DisplayOrder != order)
        {
            existing.DisplayOrder = order;
            changed = true;
        }
        if (!existing.IsActive)
        {
            existing.IsActive = true;
            changed = true;
        }
        if (existing.IsDeleted)
        {
            existing.IsDeleted = false;
            existing.DeletedAt = null;
            changed = true;
        }
        if (changed)
        {
            existing.ModifiedAt = now;
        }

        return changed;
    }

    private static async Task<int> MergeAndRetireOldPermissionsAsync(
        IdentityDbContext context,
        IReadOnlyList<string> oldKeys,
        Permission target,
        Dictionary<string, Permission> existingByKey,
        DateTime now,
        CancellationToken ct
    )
    {
        var retired = 0;
        foreach (var oldKey in oldKeys)
        {
            if (
                string.Equals(
                    oldKey,
                    $"{target.Resource}.{target.Action}",
                    StringComparison.OrdinalIgnoreCase
                )
                || !existingByKey.TryGetValue(oldKey, out var oldPerm)
                || !oldPerm.IsSystem
                || oldPerm.Id == target.Id
            )
            {
                continue;
            }

            // Copy active RolePermission grants from old PermissionId to target PermissionId
            var targetRoleIds = await context
                .Set<RolePermission>()
                .IgnoreQueryFilters()
                .Where(rp => rp.PermissionId == target.Id && !rp.IsDeleted)
                .Select(rp => rp.RoleId)
                .ToHashSetAsync(ct);

            var oldRoleGrants = await context
                .Set<RolePermission>()
                .IgnoreQueryFilters()
                .Where(rp => rp.PermissionId == oldPerm.Id && !rp.IsDeleted)
                .ToListAsync(ct);

            foreach (var grant in oldRoleGrants)
            {
                if (!targetRoleIds.Contains(grant.RoleId))
                {
                    await context
                        .Set<RolePermission>()
                        .AddAsync(
                            new RolePermission
                            {
                                Id = Guid.NewGuid(),
                                RoleId = grant.RoleId,
                                PermissionId = target.Id,
                                ScopeOverride = grant.ScopeOverride,
                                RecordScope = grant.RecordScope,
                                RestrictedFieldsJson = grant.RestrictedFieldsJson,
                                IsActive = grant.IsActive,
                                CreatedAt = now,
                            },
                            ct
                        );
                    targetRoleIds.Add(grant.RoleId);
                }
            }

            // Copy active TenantPermission grants from old PermissionId to target PermissionId
            var targetTenantIds = await context
                .Set<TenantPermission>()
                .IgnoreQueryFilters()
                .Where(tp => tp.PermissionId == target.Id && !tp.IsDeleted)
                .Select(tp => tp.TenantId)
                .ToHashSetAsync(ct);

            var oldTenantGrants = await context
                .Set<TenantPermission>()
                .IgnoreQueryFilters()
                .Where(tp => tp.PermissionId == oldPerm.Id && !tp.IsDeleted)
                .ToListAsync(ct);

            foreach (var tp in oldTenantGrants)
            {
                if (!targetTenantIds.Contains(tp.TenantId))
                {
                    await context
                        .Set<TenantPermission>()
                        .AddAsync(
                            new TenantPermission
                            {
                                Id = Guid.NewGuid(),
                                TenantId = tp.TenantId,
                                PermissionId = target.Id,
                                AssignedBy = tp.AssignedBy,
                                AssignedAt = tp.AssignedAt,
                                IsActive = tp.IsActive,
                                CreatedAt = now,
                            },
                            ct
                        );
                    targetTenantIds.Add(tp.TenantId);
                }
            }

            if (!oldPerm.IsDeleted || oldPerm.IsActive)
            {
                oldPerm.IsActive = false;
                oldPerm.IsDeleted = true;
                oldPerm.DeletedAt = now;
                oldPerm.ModifiedAt = now;
                retired++;
            }
        }

        return retired;
    }
}
