using Core.Application.Authorization;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Infrastructure.Services;

public sealed partial class AdminSecurityService
{
    private static void RegisterWinningRecordScope(
        Dictionary<string, string> permissionRecordScopes,
        string code,
        RecordScopeKind recordScope
    )
    {
        var canonicalRecordScope = RecordScopeNames.ToCanonicalString(recordScope);
        if (
            !permissionRecordScopes.TryGetValue(code, out var existingRecordScopeRaw)
            || (
                RecordScopeNames.TryParse(existingRecordScopeRaw, out var existingRs)
                && BoundGrantEvaluator.ScopeDominates(recordScope, existingRs)
            )
        )
        {
            permissionRecordScopes[code] = canonicalRecordScope;
        }
    }

    private static OrgConstraintSet BuildOrgConstraintsForScope(
        RecordScopeKind recordScope,
        Guid? grantTenantId,
        IReadOnlyList<OperationalScopeGrant>? opGrants
    )
    {
        if (
            !grantTenantId.HasValue
            || opGrants is null
            || opGrants.Count == 0
            || recordScope
                is not (
                    RecordScopeKind.Branch
                    or RecordScopeKind.Department
                    or RecordScopeKind.OperationalUnit
                )
        )
        {
            return OrgConstraintSet.Unrestricted;
        }

        HashSet<Guid>? branches = null;
        HashSet<Guid>? departments = null;
        HashSet<Guid>? sites = null;
        HashSet<Guid>? facilities = null;
        HashSet<Guid>? resources = null;

        foreach (var og in opGrants)
        {
            if (og.TenantId != grantTenantId.Value)
            {
                continue;
            }

            switch (og.TargetKind)
            {
                case OperationalScopeTargetKind.Branch when recordScope == RecordScopeKind.Branch:
                    (branches ??= []).Add(og.TargetId);
                    break;
                case OperationalScopeTargetKind.Department
                    when recordScope == RecordScopeKind.Department:
                    (departments ??= []).Add(og.TargetId);
                    break;
                case OperationalScopeTargetKind.Site
                    when recordScope == RecordScopeKind.OperationalUnit:
                    (sites ??= []).Add(og.TargetId);
                    break;
                case OperationalScopeTargetKind.Facility
                    when recordScope == RecordScopeKind.OperationalUnit:
                    (facilities ??= []).Add(og.TargetId);
                    break;
                case OperationalScopeTargetKind.Resource
                    when recordScope == RecordScopeKind.OperationalUnit:
                    (resources ??= []).Add(og.TargetId);
                    break;
            }
        }

        if (recordScope == RecordScopeKind.Branch && branches is null)
        {
            branches = [];
        }
        else if (recordScope == RecordScopeKind.Department && departments is null)
        {
            departments = [];
        }
        else if (
            recordScope == RecordScopeKind.OperationalUnit
            && sites is null
            && facilities is null
            && resources is null
        )
        {
            sites = [];
        }

        return new OrgConstraintSet(branches, departments, sites, facilities, resources);
    }

    /// <summary>
    /// Computes precedence rank for a permission scope override.
    /// Rank: own (1) &lt; own_tenant / null (2) &lt; hierarchy (3) &lt; all_tenants / all / global (4).
    /// </summary>
    private static int GetScopeRank(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            return 2;
        }

        return scope.Trim().ToLowerInvariant() switch
        {
            "own" => 1,
            "own_tenant" => 2,
            "hierarchy" or "context_tenant" => 3,
            "all_tenants" or "all" or "global" => 4,
            _ => 0,
        };
    }
}
