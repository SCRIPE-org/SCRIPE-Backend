using System.Text.Json;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Active delegation hydration and grantor/tenant/FLS intersection for <see cref="UserRepository"/>.
/// </summary>
public partial class UserRepository
{
    private sealed record LiveGrantorSnapshot(
        Guid Id,
        bool IsSovereign,
        HashSet<string> UnrestrictedPermCodes
    );

    private async Task PopulateActiveDelegationsAsync(
        global::Identity.Domain.Entities.User user,
        Guid id,
        DateTime now,
        IEnumerable<(string Resource, string Action, bool PlatformOnly)>? tenantPermissions,
        CancellationToken ct
    )
    {
        var activeDelegations = await Context
            .Set<UserDelegation>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d =>
                d.DelegateUserId == id
                && d.TenantId == user.TenantId
                && !d.IsDeleted
                && d.RevokedAtUtc == null
                && d.ExpiresAtUtc > now
                && (
                    d.DelegationType == "VacationActingAs"
                    || d.DelegationType == "BreakGlass"
                    || d.DelegationType == "Delegation"
                )
            )
            .Select(d => new
            {
                d.DelegationType,
                d.PrincipalUserId,
                d.GrantedScopesJson,
                d.StartsAtUtc,
                d.ExpiresAtUtc,
            })
            .ToListAsync(ct);

        if (activeDelegations.Count == 0)
        {
            return;
        }

        var isTenantPrincipal =
            user.TenantId.HasValue && !(user.IsProtected && user.IsSuperUser);
        var tenantEntitledCodes =
            isTenantPrincipal && tenantPermissions is not null
                ? tenantPermissions
                    .Where(tp => !tp.PlatformOnly)
                    .Select(tp => $"{tp.Resource}.{tp.Action}")
                    .ToHashSet(StringComparer.OrdinalIgnoreCase)
                : null;

        var grantorIds = activeDelegations
            .Select(d => d.PrincipalUserId)
            .Where(pid => pid != Guid.Empty)
            .Distinct()
            .ToList();

        var grantorLive = await LoadLiveGrantorsAsync(grantorIds, now, ct);

        var granted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTime? nearestBoundary = null;
        HashSet<string>? breakGlassCustodyCeiling = null;
        var custodyLoaded = false;

        foreach (var d in activeDelegations)
        {
            var nextBoundary = d.StartsAtUtc > now ? d.StartsAtUtc : d.ExpiresAtUtc;
            if (nearestBoundary is null || nextBoundary < nearestBoundary.Value)
            {
                nearestBoundary = nextBoundary;
            }

            if (d.StartsAtUtc > now || string.IsNullOrWhiteSpace(d.GrantedScopesJson))
            {
                continue;
            }

            if (!grantorLive.TryGetValue(d.PrincipalUserId, out var grantor))
            {
                continue;
            }

            var isBreakGlass = string.Equals(
                d.DelegationType,
                "BreakGlass",
                StringComparison.OrdinalIgnoreCase
            );

            HashSet<string>? allowedCodes;
            if (isBreakGlass)
            {
                if (d.PrincipalUserId != id)
                {
                    continue;
                }

                if (HasStandingBreakGlassEligibility(user))
                {
                    allowedCodes = null;
                }
                else
                {
                    if (!custodyLoaded)
                    {
                        breakGlassCustodyCeiling = await ResolveBreakGlassCustodyCeilingAsync(
                            user,
                            id,
                            now,
                            ct
                        );
                        custodyLoaded = true;
                    }

                    allowedCodes = breakGlassCustodyCeiling;
                }
            }
            else
            {
                allowedCodes = grantor.IsSovereign ? null : grantor.UnrestrictedPermCodes;
            }

            AddFilteredDelegatedScopes(
                d.GrantedScopesJson,
                tenantEntitledCodes,
                allowedCodes,
                granted
            );
        }

        user.ActiveDelegatedPermissions = granted.ToList();
        user.NearestDelegationBoundaryUtc = nearestBoundary;
    }

    private static void AddFilteredDelegatedScopes(
        string grantedScopesJson,
        HashSet<string>? tenantEntitledCodes,
        HashSet<string>? allowedCodes,
        HashSet<string> destination
    )
    {
        try
        {
            var scopes = JsonSerializer.Deserialize<List<string>>(grantedScopesJson);
            if (scopes is null)
            {
                return;
            }

            foreach (var s in scopes)
            {
                var code = s?.Trim();
                if (
                    string.IsNullOrWhiteSpace(code)
                    || code == "*"
                    || code.EndsWith(".*", StringComparison.Ordinal)
                )
                {
                    continue;
                }

                if (tenantEntitledCodes is not null && !tenantEntitledCodes.Contains(code))
                {
                    continue;
                }

                if (allowedCodes is not null && !allowedCodes.Contains(code))
                {
                    continue;
                }

                destination.Add(code);
            }
        }
        catch (JsonException) { }
    }
}
