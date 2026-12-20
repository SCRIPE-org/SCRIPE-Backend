using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Role metadata, permission matrix synchronization, and workspace entry policy seeding for the
/// sovereign <c>SCRIPE</c> internal tenant under <see cref="IdentityDevDataSeeder"/>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task<Dictionary<string, Role>> EnsureScripeRbacRolesAndPermissionsAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        List<Permission> tenantEligiblePerms,
        HashSet<Guid> disallowedPermIds,
        DateTime utcNow,
        ILogger logger,
        CancellationToken ct
    )
    {
        var specs = GetScripeRbacRoleSpecs(scripeTenantId);
        var specCodes = specs.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingRoles = await context
            .Roles.IgnoreQueryFilters()
            .Where(r => r.TenantId == scripeTenantId && specCodes.Contains(r.Code))
            .ToListAsync(ct);

        var rolesByCode = new Dictionary<string, Role>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in existingRoles)
        {
            rolesByCode[existing.Code] = existing;
        }

        var hasRoleChanges = false;
        foreach (var spec in specs)
        {
            if (!rolesByCode.TryGetValue(spec.Code, out var role))
            {
                var roleId = spec.DeterministicRoleId
                    ?? DevSeedConstants.CreateDeterministicGuid(
                        scripeTenantId,
                        $"ScripeRole:{spec.Code}",
                        1
                    );

                role = new Role
                {
                    Id = roleId,
                    TenantId = scripeTenantId,
                    Code = spec.Code,
                    NameEn = spec.NameEn,
                    NameAr = spec.NameAr,
                    DescriptionEn = spec.DescriptionEn,
                    DescriptionAr = spec.DescriptionAr,
                    Priority = spec.Priority,
                    IsSystem = spec.IsSystem,
                    IsDeletable = !spec.IsSystem,
                    IsTenantSuperAdmin = false,
                    IsDefaultRole = spec.IsDefaultRole,
                    IsPermissionLocked = false,
                    DefaultLandingTarget = spec.DefaultLandingTarget,
                    IsLandingEnforced = spec.IsLandingEnforced,
                    IsActive = true,
                    IsDeleted = false,
                    CreatedAt = utcNow.AddMonths(-6),
                };

                await context.Roles.AddAsync(role, ct);
                rolesByCode[spec.Code] = role;
                hasRoleChanges = true;
            }
            else if (ApplyScripeRoleMetadata(role, spec))
            {
                hasRoleChanges = true;
            }
        }

        if (hasRoleChanges)
        {
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            var reloaded = await context
                .Roles.IgnoreQueryFilters()
                .Where(r => r.TenantId == scripeTenantId && specCodes.Contains(r.Code))
                .ToListAsync(ct);
            rolesByCode = reloaded.ToDictionary(r => r.Code, StringComparer.OrdinalIgnoreCase);
        }

        var permByCode = tenantEligiblePerms
            .GroupBy(p => $"{p.Resource}.{p.Action}", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        if (permByCode.Count == 0 && disallowedPermIds.Count == 0)
            return rolesByCode;

        var isInMemory =
            context.Database.ProviderName?.EndsWith("InMemory", StringComparison.OrdinalIgnoreCase)
            == true;

        var syncedPermCount = 0;
        foreach (var spec in specs)
        {
            var role = rolesByCode[spec.Code];
            var desiredByPermId = BuildDesiredPermissionsById(
                spec.Code,
                spec.Permissions,
                permByCode
            );

            syncedPermCount += await SyncSingleScripeRolePermissionsAsync(
                context,
                role,
                desiredByPermId,
                disallowedPermIds,
                hasFullCatalog: permByCode.Count > 0,
                isInMemory,
                utcNow,
                ct
            );
        }

        if (syncedPermCount > 0)
        {
            logger.LogInformation(
                "Synchronized {Count} role-permission changes across {RoleCount} SCRIPE internal roles",
                syncedPermCount,
                specs.Count
            );
        }

        return rolesByCode;
    }

    private static bool ApplyScripeRoleMetadata(Role role, ScripeRoleMatrixSpec spec)
    {
        var changed = false;
        if (role.NameEn != spec.NameEn)
        {
            role.NameEn = spec.NameEn;
            changed = true;
        }
        if (role.NameAr != spec.NameAr)
        {
            role.NameAr = spec.NameAr;
            changed = true;
        }
        if (role.DescriptionEn != spec.DescriptionEn)
        {
            role.DescriptionEn = spec.DescriptionEn;
            changed = true;
        }
        if (role.DescriptionAr != spec.DescriptionAr)
        {
            role.DescriptionAr = spec.DescriptionAr;
            changed = true;
        }
        if (role.Priority != spec.Priority)
        {
            role.Priority = spec.Priority;
            changed = true;
        }
        if (role.IsSystem != spec.IsSystem)
        {
            role.IsSystem = spec.IsSystem;
            changed = true;
        }
        if (role.IsDeletable != !spec.IsSystem)
        {
            role.IsDeletable = !spec.IsSystem;
            changed = true;
        }
        if (role.IsTenantSuperAdmin)
        {
            role.IsTenantSuperAdmin = false;
            changed = true;
        }
        if (role.IsDefaultRole != spec.IsDefaultRole)
        {
            role.IsDefaultRole = spec.IsDefaultRole;
            changed = true;
        }
        if (role.DefaultLandingTarget != spec.DefaultLandingTarget)
        {
            role.DefaultLandingTarget = spec.DefaultLandingTarget;
            changed = true;
        }
        if (role.IsLandingEnforced != spec.IsLandingEnforced)
        {
            role.IsLandingEnforced = spec.IsLandingEnforced;
            changed = true;
        }
        if (!role.IsActive)
        {
            role.IsActive = true;
            changed = true;
        }
        if (role.IsDeleted)
        {
            role.IsDeleted = false;
            role.DeletedAt = null;
            changed = true;
        }
        if (changed)
        {
            role.AdvanceRowVersion();
        }
        return changed;
    }

    private static Dictionary<
        Guid,
        (string Scope, string FlsJson, string? RecordScope)
    > BuildDesiredPermissionsById(
        string roleCode,
        IReadOnlyDictionary<string, (string Scope, string FlsJson)> specPermissions,
        IReadOnlyDictionary<string, Guid> permByCode
    )
    {
        var desired = new Dictionary<Guid, (string Scope, string FlsJson, string? RecordScope)>();
        foreach (var (code, (scope, flsJson)) in specPermissions)
        {
            if (permByCode.TryGetValue(code, out var permId))
            {
                var recordScope = ResolveScripeRoleRecordScope(roleCode, code, scope);
                desired[permId] = (scope, flsJson, recordScope);
            }
        }
        return desired;
    }

    private static string? ResolveScripeRoleRecordScope(
        string roleCode,
        string permissionCode,
        string scopeOverride
    )
    {
        if (!permissionCode.StartsWith("crm.", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (
            permissionCode.Equals("crm.leads.triage_unassigned", StringComparison.OrdinalIgnoreCase)
        )
        {
            return roleCode.Equals("T_SCRIPE_CRM_MANAGER", StringComparison.OrdinalIgnoreCase)
                ? "tenant_all"
                : "unassigned";
        }

        return roleCode.ToUpperInvariant() switch
        {
            "T_SCRIPE_CRM_MANAGER" => "tenant_all",
            "T_SCRIPE_EXEC_LEAD" => "tenant_all",
            "T_SCRIPE_AUDITOR" => "tenant_all",
            "T_SCRIPE_FIN_CTRL" => "tenant_all",
            "T_SCRIPE_CRM_SALES_REP" => permissionCode.StartsWith(
                "crm.accounts.",
                StringComparison.OrdinalIgnoreCase
            )
            || permissionCode.StartsWith("crm.contacts.", StringComparison.OrdinalIgnoreCase)
            || permissionCode.StartsWith("crm.activities.", StringComparison.OrdinalIgnoreCase)
                ? "team"
                : "own",
            "T_SCRIPE_CRM_SDR" => permissionCode.StartsWith(
                "crm.accounts.",
                StringComparison.OrdinalIgnoreCase
            ) || permissionCode.StartsWith("crm.contacts.", StringComparison.OrdinalIgnoreCase)
                ? "team"
                : "own",
            _ => string.Equals(scopeOverride, "own", StringComparison.OrdinalIgnoreCase)
                ? "own"
                : "tenant_all",
        };
    }
}
