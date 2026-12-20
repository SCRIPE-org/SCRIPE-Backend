using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Aggregated departmental role templates mapped across tenant modules and permissions.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<(Guid SuperRoleId, Guid VenueMgrRoleId)> SeedTenantCoreRolesAsync(
        IdentityDbContext context,
        TenantContentConfig tc,
        List<Permission> tenantEligiblePerms,
        CancellationToken ct
    )
    {
        // ── 2. Roles for Tenant ──
        var superRoleCode = $"T_{tc.Code}_SA";
        var superRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == superRoleCode && r.TenantId == tc.TenantId, ct);
        if (superRole == null)
        {
            superRole = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = $"Super Admin - {tc.Code}",
                NameAr = $"المدير الأعلى - {tc.Code}",
                Code = superRoleCode,
                DescriptionEn = "Full operational control within tenant",
                DescriptionAr = "صلاحيات الإدارة الكاملة للمستأجر",
                TenantId = tc.TenantId,
                IsSystem = false,
                IsTenantSuperAdmin = true,
                IsDeletable = false,
                IsActive = true,
                Priority = 0,
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            };
            await context.Roles.AddAsync(superRole, ct);
            await context.SaveChangesAsync(ct);
        }

        // Assign all tenant-eligible permissions to Tenant Super Admin role (idempotently)
        var existingSuperRolePerms = await context
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == superRole.Id)
            .ToListAsync(ct);
        var existingSuperRolePermSet = existingSuperRolePerms
            .Select(rp => rp.PermissionId)
            .ToHashSet();

        var backfilledSuperScope = false;
        foreach (var rp in existingSuperRolePerms)
        {
            if (string.IsNullOrWhiteSpace(rp.RecordScope))
            {
                rp.RecordScope = "tenant_all";
                backfilledSuperScope = true;
            }
        }
        if (backfilledSuperScope)
        {
            await context.SaveChangesAsync(ct);
        }

        var missingSuperRolePerms = tenantEligiblePerms
            .Where(p => !existingSuperRolePermSet.Contains(p.Id))
            .GroupBy(p => p.Id)
            .Select(g => g.First())
            .Select(p => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = superRole.Id,
                PermissionId = p.Id,
                ScopeOverride = "own_tenant",
                RecordScope = "tenant_all",
                RestrictedFieldsJson = "[]",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            })
            .ToList();

        await AddRolePermissionsRespectingLockAsync(context, superRole, missingSuperRolePerms, ct);

        var venueMgrCode = $"T_{tc.Code}_VM";
        var venueMgrRole = await context
            .Roles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Code == venueMgrCode && r.TenantId == tc.TenantId, ct);
        if (venueMgrRole == null)
        {
            venueMgrRole = new Role
            {
                Id = Guid.NewGuid(),
                NameEn = $"Venue Manager - {tc.Code}",
                NameAr = $"مدير المنشآت والملاعب - {tc.Code}",
                Code = venueMgrCode,
                DescriptionEn = "Responsible for facilities, pitches, and schedule allocations",
                DescriptionAr = "مسؤول عن إدارة الملاعب والمنشآت وتأكيد الحجوزات",
                TenantId = tc.TenantId,
                IsSystem = false,
                IsDeletable = true,
                IsActive = true,
                Priority = 100,
                CreatedAt = DateTime.UtcNow.AddMonths(-9),
            };
            await context.Roles.AddAsync(venueMgrRole, ct);
            await context.SaveChangesAsync(ct);
        }

        // Assign relevant venue/scheduling permissions (idempotently)
        var venuePermCandidates = tenantEligiblePerms
            .Where(p =>
                p.Resource.Contains("venue", StringComparison.OrdinalIgnoreCase)
                || p.Resource.Contains("facility", StringComparison.OrdinalIgnoreCase)
                || p.Resource.Contains("reservation", StringComparison.OrdinalIgnoreCase)
                || p.Resource.Contains("schedul", StringComparison.OrdinalIgnoreCase)
            )
            .GroupBy(p => p.Id)
            .Select(g => g.First())
            .ToList();

        var existingVenueRolePermIds = await context
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => rp.RoleId == venueMgrRole.Id)
            .Select(rp => rp.PermissionId)
            .ToListAsync(ct);
        var existingVenueRolePermSet = existingVenueRolePermIds.ToHashSet();

        var missingVenueRolePerms = venuePermCandidates
            .Where(p => !existingVenueRolePermSet.Contains(p.Id))
            .Select(p => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = venueMgrRole.Id,
                PermissionId = p.Id,
                ScopeOverride = "own_tenant",
                RestrictedFieldsJson = "[]",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-9),
            })
            .ToList();

        await AddRolePermissionsRespectingLockAsync(
            context,
            venueMgrRole,
            missingVenueRolePerms,
            ct
        );
        return (superRole.Id, venueMgrRole.Id);
    }

    private static async Task AddRolePermissionsRespectingLockAsync(
        IdentityDbContext context,
        Role role,
        List<RolePermission> missingRolePerms,
        CancellationToken ct
    )
    {
        if (missingRolePerms.Count == 0)
        {
            return;
        }

        var isInMemory =
            context.Database.ProviderName?.EndsWith("InMemory", StringComparison.OrdinalIgnoreCase)
            == true;
        var wasLocked = role.IsPermissionLocked;
        if (wasLocked)
        {
            await SetScripeRoleLockAsync(context, role.Id, false, isInMemory, ct);
        }

        try
        {
            await context.RolePermissions.AddRangeAsync(missingRolePerms, ct);
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();
        }
        finally
        {
            if (wasLocked)
            {
                await SetScripeRoleLockAsync(context, role.Id, true, isInMemory, ct);
                context.ChangeTracker.Clear();
            }
        }
    }
}
