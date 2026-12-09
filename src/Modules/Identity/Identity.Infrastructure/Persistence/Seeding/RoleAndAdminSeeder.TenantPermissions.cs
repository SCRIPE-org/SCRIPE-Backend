using Core.Application.Authorization;
using Core.Domain.ReferenceData;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Tenant super-admin role permission synchronization honoring edition entitlements.
/// </summary>
public static partial class RoleAndAdminSeeder
{
    private static bool IsScripeInternalEligiblePermission(Permission permission) =>
        !permission.PlatformOnly
        && !permission.Resource.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(permission.RequiredModule, "Plugins", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(
            permission.RequiredModule,
            "Marketplace",
            StringComparison.OrdinalIgnoreCase
        );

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

        var tenantIds = tenantSuperAdminRoles.Select(r => r.TenantId!.Value).Distinct().ToList();
        var tenantMetaById = await context
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => tenantIds.Contains(t.Id))
            .Select(t => new
            {
                t.Id,
                t.Code,
                t.EditionName,
                t.Kind,
            })
            .ToDictionaryAsync(t => t.Id, ct);

        var nonPlatformPermissions = allPermissions.Where(p => !p.PlatformOnly).ToList();
        var nonPlatformIds = nonPlatformPermissions.Select(p => p.Id).ToHashSet();
        var scripeEligiblePermissions = allPermissions
            .Where(IsScripeInternalEligiblePermission)
            .ToList();
        var scripeEligibleIds = scripeEligiblePermissions.Select(p => p.Id).ToHashSet();

        foreach (var role in tenantSuperAdminRoles)
        {
            var tenantId = role.TenantId!.Value;
            var isInternalScripe =
                tenantMetaById.TryGetValue(tenantId, out var meta)
                && (
                    meta.Kind == TenantKind.Internal
                    || string.Equals(
                        meta.Code,
                        InternalTenantConstants.ScripeTenantCode,
                        StringComparison.OrdinalIgnoreCase
                    )
                    || string.Equals(
                        meta.EditionName,
                        InternalTenantConstants.ScripeInternalEditionName,
                        StringComparison.OrdinalIgnoreCase
                    )
                );

            var targetPermissions = isInternalScripe
                ? scripeEligiblePermissions
                : nonPlatformPermissions;
            var targetPermIds = isInternalScripe ? scripeEligibleIds : nonPlatformIds;

            // 1. Ensure tenant has all active eligible permissions and prune retired/disallowed grants
            var staleTenantPerms = await context
                .Set<TenantPermission>()
                .IgnoreQueryFilters()
                .Where(tp => tp.TenantId == tenantId && !targetPermIds.Contains(tp.PermissionId))
                .ToListAsync(ct);

            if (staleTenantPerms.Count > 0)
            {
                context.Set<TenantPermission>().RemoveRange(staleTenantPerms);
                await context.SaveChangesAsync(ct);
                context.ChangeTracker.Clear();
            }

            var existingTenantPermIds = await context
                .Set<TenantPermission>()
                .IgnoreQueryFilters()
                .Where(tp => tp.TenantId == tenantId && !tp.IsDeleted)
                .Select(tp => tp.PermissionId)
                .ToHashSetAsync(ct);

            var newTenantPerms = new List<TenantPermission>();
            foreach (var perm in targetPermissions)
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
                    var trackedRole = await context
                        .Roles.IgnoreQueryFilters()
                        .FirstOrDefaultAsync(r => r.Id == role.Id, ct);
                    if (trackedRole != null)
                    {
                        trackedRole.IsPermissionLocked = false;
                        await context.SaveChangesAsync(ct);
                    }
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

            var staleRolePerms = await context
                .Set<RolePermission>()
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id && !targetPermIds.Contains(rp.PermissionId))
                .ToListAsync(ct);

            if (staleRolePerms.Count > 0)
            {
                context.Set<RolePermission>().RemoveRange(staleRolePerms);
                await context.SaveChangesAsync(ct);
                context.ChangeTracker.Clear();
            }

            var existingRolePerms = await context
                .Set<RolePermission>()
                .IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id && !rp.IsDeleted)
                .ToListAsync(ct);

            var backfilledRecordScopeCount = 0;
            foreach (var existingRp in existingRolePerms)
            {
                if (string.IsNullOrWhiteSpace(existingRp.RecordScope))
                {
                    existingRp.RecordScope = RecordScopeNames.TenantAll;
                    existingRp.ModifiedAt = DateTime.UtcNow;
                    backfilledRecordScopeCount++;
                }
            }

            if (backfilledRecordScopeCount > 0)
            {
                await context.SaveChangesAsync(ct);
                context.ChangeTracker.Clear();
            }

            var existingRolePermIds = existingRolePerms.Select(rp => rp.PermissionId).ToHashSet();

            var newRolePerms = new List<RolePermission>();
            foreach (var perm in targetPermissions)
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
                            RecordScope = RecordScopeNames.TenantAll,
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
                    var trackedRole = await context
                        .Roles.IgnoreQueryFilters()
                        .FirstOrDefaultAsync(r => r.Id == role.Id, ct);
                    if (trackedRole != null)
                    {
                        trackedRole.IsPermissionLocked = true;
                        await context.SaveChangesAsync(ct);
                    }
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
