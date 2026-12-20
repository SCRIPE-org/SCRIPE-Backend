using Core.Domain.ReferenceData;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace API.Catalog;

public sealed partial class EssentialCatalogDiffService
{
    private IDisposable BeginCatalogDiffScope()
    {
        if (
            _currentUser is { IsAuthenticated: true }
            && !_currentUser.IsSystemProtectedAdmin
            && _currentUser.ClaimTenantId.HasValue
        )
        {
            throw new UnauthorizedAccessException(
                "Essential catalog drift inspection is restricted to platform administrators and CLI startup."
            );
        }

        return _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "EssentialCatalogDiffService.ComputeDiff"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.PlatformCrossTenant,
                "EssentialCatalogDiffService.ComputeDiff"
            );
    }

    private async Task<(
        CatalogDomainDiff RoleDiff,
        CatalogScripeInternalHealth Health
    )> DiffSystemRolesAndInternalAsync(
        IReadOnlyList<CatalogPermissionItem> codePerms,
        CancellationToken ct
    )
    {
        var dbPerms = await _identityDb
            .Permissions.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct);
        var codeById = dbPerms.ToDictionary(p => p.Id, p => $"{p.Resource}.{p.Action}");

        var allExpectedCodes = codePerms
            .Select(p => p.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var internalEligibleCodes = codePerms
            .Where(p => p.ScripeInternalEligible)
            .Select(p => p.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var roles = await _identityDb
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .ToListAsync(ct);
        var saRole = roles.FirstOrDefault(r => r.Code == "SYSTEM_SUPER_ADMIN");
        var internalTenant = await _identityDb
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode, ct);

        var internalRole = internalTenant is null
            ? null
            : roles.FirstOrDefault(r =>
                r.TenantId == internalTenant.Id
                && r.Code == InternalTenantConstants.ScripeTenantSuperAdminRoleCode
            );

        var missing = new List<CatalogDriftEntry>();
        var orphaned = new List<CatalogDriftEntry>();
        var issues = new List<string>();

        int saCount = 0,
            internalRolePermCount = 0,
            internalTenantPermCount = 0;

        if (saRole is null)
        {
            missing.Add(
                new CatalogDriftEntry(
                    "role:SYSTEM_SUPER_ADMIN",
                    "missing",
                    "Platform super admin role missing"
                )
            );
            issues.Add("SYSTEM_SUPER_ADMIN role missing");
        }
        else
        {
            var grantedCodes = await GetGrantedPermissionCodesForRoleAsync(saRole.Id, codeById, ct);
            saCount = grantedCodes.Count;
            foreach (var c in allExpectedCodes.Where(c => !grantedCodes.Contains(c)))
                missing.Add(
                    new CatalogDriftEntry(
                        $"SYSTEM_SUPER_ADMIN:{c}",
                        "missing",
                        "Missing grant on SYSTEM_SUPER_ADMIN"
                    )
                );
            foreach (var c in grantedCodes.Where(c => !allExpectedCodes.Contains(c)))
                orphaned.Add(
                    new CatalogDriftEntry(
                        $"SYSTEM_SUPER_ADMIN:{c}",
                        "orphaned",
                        "Stale grant on SYSTEM_SUPER_ADMIN"
                    )
                );
        }

        if (internalTenant is null)
        {
            missing.Add(
                new CatalogDriftEntry(
                    $"tenant:{InternalTenantConstants.ScripeTenantCode}",
                    "missing",
                    "SCRIPE internal tenant missing"
                )
            );
            issues.Add("SCRIPE internal tenant missing");
        }
        else
        {
            if (internalTenant.Kind != TenantKind.Internal)
                issues.Add($"SCRIPE tenant Kind is {internalTenant.Kind}, expected Internal");
            if (internalTenant.EditionName != InternalTenantConstants.ScripeInternalEditionName)
                issues.Add(
                    $"SCRIPE tenant EditionName is '{internalTenant.EditionName}', expected '{InternalTenantConstants.ScripeInternalEditionName}'"
                );

            var tpPermIds = await _identityDb
                .Set<TenantPermission>()
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(tp => tp.TenantId == internalTenant.Id && !tp.IsDeleted && tp.IsActive)
                .Select(tp => tp.PermissionId)
                .ToListAsync(ct);
            var tpCodes = tpPermIds
                .Where(codeById.ContainsKey)
                .Select(id => codeById[id])
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            internalTenantPermCount = tpCodes.Count;

            foreach (var c in internalEligibleCodes.Where(c => !tpCodes.Contains(c)))
                missing.Add(
                    new CatalogDriftEntry(
                        $"SCRIPE_TENANT:{c}",
                        "missing",
                        "Missing SCRIPE tenant permission pool grant"
                    )
                );
            foreach (var c in tpCodes.Where(c => !internalEligibleCodes.Contains(c)))
                orphaned.Add(
                    new CatalogDriftEntry(
                        $"SCRIPE_TENANT:{c}",
                        "orphaned",
                        "Stale or disallowed SCRIPE tenant permission pool grant"
                    )
                );
        }

        if (internalRole is null)
        {
            missing.Add(
                new CatalogDriftEntry(
                    $"role:{InternalTenantConstants.ScripeTenantSuperAdminRoleCode}",
                    "missing",
                    "T_SCRIPE_SA role missing"
                )
            );
            issues.Add("T_SCRIPE_SA role missing");
        }
        else
        {
            var rCodes = await GetGrantedPermissionCodesForRoleAsync(internalRole.Id, codeById, ct);
            internalRolePermCount = rCodes.Count;
            foreach (var c in internalEligibleCodes.Where(c => !rCodes.Contains(c)))
                missing.Add(
                    new CatalogDriftEntry(
                        $"T_SCRIPE_SA:{c}",
                        "missing",
                        "Missing permission on T_SCRIPE_SA"
                    )
                );
            foreach (var c in rCodes.Where(c => !internalEligibleCodes.Contains(c)))
                orphaned.Add(
                    new CatalogDriftEntry(
                        $"T_SCRIPE_SA:{c}",
                        "orphaned",
                        "Stale or disallowed permission on T_SCRIPE_SA"
                    )
                );
        }

        var settings = internalTenant is null
            ? null
            : await _identityDb
                .TenantSettings.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.TenantId == internalTenant.Id && !s.IsDeleted, ct);
        var hasUnlimitedSettings =
            settings is not null
            && settings.MaxAdmins == -1
            && settings.MaxRoles == -1
            && settings.MaxSubTenants == -1;
        if (internalTenant is not null && !hasUnlimitedSettings)
            issues.Add("SCRIPE tenant settings missing or not unlimited (-1)");

        var internalEdition = await _entitlementsDb
            .Editions.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.Name == InternalTenantConstants.ScripeInternalEditionName && !e.IsDeleted,
                ct
            );
        var hasActiveLifetimeSub =
            internalTenant is not null
            && internalEdition is not null
            && await _entitlementsDb
                .TenantSubscriptions.IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(
                    s =>
                        s.TenantId == internalTenant.Id
                        && s.EditionId == internalEdition.Id
                        && !s.IsDeleted
                        && s.IsActive
                        && s.Status == SubscriptionStatus.Active
                        && s.Type == SubscriptionType.Lifetime,
                    ct
                );
        if (internalTenant is not null && !hasActiveLifetimeSub)
            issues.Add("SCRIPE tenant missing active Lifetime subscription on scripe-internal");

        var health = new CatalogScripeInternalHealth(
            TenantExists: internalTenant is not null
                && !internalTenant.IsDeleted
                && internalTenant.IsActive,
            IsInternalKind: internalTenant?.Kind == TenantKind.Internal,
            HasInternalEditionName: internalTenant?.EditionName
                == InternalTenantConstants.ScripeInternalEditionName,
            HasUnlimitedSettings: hasUnlimitedSettings,
            HasSuperAdminRole: internalRole is not null,
            InternalRolePermissionCount: internalRolePermCount,
            InternalTenantPermissionCount: internalTenantPermCount,
            ExpectedEligiblePermissionCount: internalEligibleCodes.Count,
            HasActiveLifetimeInternalSubscription: hasActiveLifetimeSub,
            SystemSuperAdminPermissionCount: saCount,
            ExpectedSystemSuperAdminPermissionCount: allExpectedCodes.Count,
            Issues: issues
        );

        var expectedTotal = allExpectedCodes.Count + (internalEligibleCodes.Count * 2);
        var actualTotal = saCount + internalRolePermCount + internalTenantPermCount;
        var roleDiff = new CatalogDomainDiff(
            "system_roles",
            expectedTotal,
            actualTotal,
            missing.Count,
            0,
            0,
            orphaned.Count,
            missing,
            [],
            [],
            orphaned
        );
        return (roleDiff, health);
    }

    private async Task<HashSet<string>> GetGrantedPermissionCodesForRoleAsync(
        Guid roleId,
        Dictionary<Guid, string> codeById,
        CancellationToken ct
    )
    {
        var ids = await _identityDb
            .Set<RolePermission>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(rp => rp.RoleId == roleId && !rp.IsDeleted && rp.IsActive)
            .Select(rp => rp.PermissionId)
            .ToListAsync(ct);

        return ids.Where(codeById.ContainsKey)
            .Select(id => codeById[id])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static List<string> DescribePermissionDiff(
        Permission existing,
        CatalogPermissionItem item
    )
    {
        var diffs = new List<string>();
        if (!existing.IsActive || existing.IsDeleted)
            diffs.Add("inactive/deleted");
        if (existing.PlatformOnly != item.PlatformOnly)
            diffs.Add($"PlatformOnly:{existing.PlatformOnly}->{item.PlatformOnly}");
        if (existing.RequiredModule != item.RequiredModule)
            diffs.Add("RequiredModule");
        if (existing.RequiredFeature != item.RequiredFeature)
            diffs.Add("RequiredFeature");
        if (existing.NameEn != item.NameEn || existing.NameAr != item.NameAr)
            diffs.Add("Names");
        if (existing.Category != item.Category)
            diffs.Add("Category");
        if (existing.DisplayOrder != item.DisplayOrder)
            diffs.Add("DisplayOrder");
        return diffs;
    }
}
