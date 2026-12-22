using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Live grantor snapshot resolution and Break-Glass custody policy evaluation for <see cref="AdminRepository"/>.
/// </summary>
public partial class UserRepository
{
    private async Task<Dictionary<Guid, LiveGrantorSnapshot>> LoadLiveGrantorsAsync(
        IReadOnlyList<Guid> grantorIds,
        DateTime now,
        CancellationToken ct
    )
    {
        if (grantorIds.Count == 0)
        {
            return new Dictionary<Guid, LiveGrantorSnapshot>();
        }

        var rows = await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(g =>
                grantorIds.Contains(g.Id)
                && !g.IsDeleted
                && g.IsActive
                && (
                    g.TenantId == null
                    || (
                        g.Tenant != null
                        && g.Tenant.IsActive
                        && !g.Tenant.IsSuspended
                        && !g.Tenant.IsDeleted
                    )
                )
            )
            .Select(g => new
            {
                g.Id,
                IsSovereign = g.IsProtected && g.IsSuperAdmin && g.TenantId == null,
                DirectPerms = g
                    .AdminRoles.Where(ar =>
                        !ar.IsDeleted
                        && ar.IsActive
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                        && !ar.Role.IsDeleted
                    )
                    .SelectMany(ar => ar.Role.RolePermissions)
                    .Where(rp => !rp.IsDeleted && rp.Permission != null && !rp.Permission.IsDeleted)
                    .Select(rp => new
                    {
                        Code = rp.Permission!.Resource + "." + rp.Permission.Action,
                        rp.ScopeOverride,
                        rp.RecordScope,
                        rp.RestrictedFieldsJson,
                    })
                    .ToList(),
            })
            .ToListAsync(ct);

        return rows.ToDictionary(
            x => x.Id,
            x => new LiveGrantorSnapshot(
                x.Id,
                x.IsSovereign,
                x.DirectPerms.Where(p =>
                        !string.Equals(p.ScopeOverride, "own", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(p.RecordScope, "own", StringComparison.OrdinalIgnoreCase)
                        && (
                            string.IsNullOrWhiteSpace(p.RestrictedFieldsJson)
                            || p.RestrictedFieldsJson == "[]"
                        )
                    )
                    .Select(p => p.Code)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase)
            )
        );
    }

    private static bool HasStandingBreakGlassEligibility(global::Identity.Domain.Entities.User admin)
    {
        var isTenantSuperAdmin = admin.AdminRoles.Any(ar =>
            ar.IsActive
            && !ar.IsDeleted
            && ar.Role is { IsDeleted: false, IsTenantSuperAdmin: true }
        );
        if (isTenantSuperAdmin)
        {
            return true;
        }

        return admin
            .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role is { IsDeleted: false })
            .SelectMany(ar => ar.Role.RolePermissions)
            .Any(rp =>
                !rp.IsDeleted
                && rp.Permission is { IsDeleted: false }
                && (
                    rp.Permission.Resource + "." + rp.Permission.Action
                    is "identity.break_glass.request"
                        or "admins.break_glass"
                        or "account.break_glass"
                )
            );
    }

    private async Task<HashSet<string>> ResolveBreakGlassCustodyCeilingAsync(
        global::Identity.Domain.Entities.User admin,
        Guid id,
        DateTime now,
        CancellationToken ct
    )
    {
        var custodyRows = await Context
            .Set<UserDelegation>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d =>
                d.DelegateAdminId == id
                && d.PrincipalAdminId != id
                && d.TenantId == admin.TenantId
                && !d.IsDeleted
                && d.RevokedAtUtc == null
                && d.StartsAtUtc <= now
                && d.ExpiresAtUtc > now
                && (
                    d.DelegationType == "SuccessionCustody"
                    || d.DelegationType == "BreakGlassPolicy"
                )
            )
            .Select(d => new { d.PrincipalAdminId, d.GrantedScopesJson })
            .ToListAsync(ct);

        var ceiling = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (custodyRows.Count == 0)
        {
            return ceiling;
        }

        var custodyGrantorIds = custodyRows
            .Select(r => r.PrincipalAdminId)
            .Where(pid => pid != Guid.Empty)
            .Distinct()
            .ToList();
        var custodyGrantors = await LoadLiveGrantorsAsync(custodyGrantorIds, now, ct);

        foreach (var row in custodyRows)
        {
            if (string.IsNullOrWhiteSpace(row.GrantedScopesJson))
            {
                continue;
            }

            if (!custodyGrantors.TryGetValue(row.PrincipalAdminId, out var grantor))
            {
                continue;
            }

            var grantorAllowed = grantor.IsSovereign ? null : grantor.UnrestrictedPermCodes;
            AddFilteredDelegatedScopes(row.GrantedScopesJson, null, grantorAllowed, ceiling);
        }

        return ceiling;
    }
}
