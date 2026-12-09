using Core.Application.Authorization;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Option D indivisible 8-tuple <see cref="BoundGrant"/> extraction and scope ranking helpers
/// for <see cref="AdminSecurityService"/>.
/// </summary>
public sealed partial class AdminSecurityService
{
    private static (
        Dictionary<string, string> PermissionRecordScopes,
        IReadOnlyList<BoundGrant> BoundGrants
    ) BuildBoundGrantsAndRecordScopes(
        Admin admin,
        bool isSystemProtectedAdmin,
        IReadOnlyList<(AdminRole AdminRole, Guid RoleId, RolePermission RolePermission)> entitledGrants
    )
    {
        var boundGrants = new List<BoundGrant>(entitledGrants.Count);
        var permissionRecordScopes = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var g in entitledGrants)
        {
            var rp = g.RolePermission;
            var ar = g.AdminRole;
            var code =
                $"{rp.Permission.Resource.ToLowerInvariant()}.{rp.Permission.Action.ToLowerInvariant()}";

            var grantTenantId = ar.TenantId ?? admin.TenantId;
            var normalizedScopeOverride = string.IsNullOrWhiteSpace(rp.ScopeOverride)
                ? null
                : rp.ScopeOverride.Trim().ToLowerInvariant();

            TenantBinding tenantBinding;
            if (isSystemProtectedAdmin)
            {
                tenantBinding = TenantBinding.Platform();
            }
            else if (
                grantTenantId.HasValue
                && (
                    ar.InheritToChildren
                    || normalizedScopeOverride is "hierarchy" or "context_tenant"
                )
            )
            {
                tenantBinding = TenantBinding.Hierarchy(grantTenantId.Value);
            }
            else if (grantTenantId.HasValue)
            {
                tenantBinding = TenantBinding.Exact(grantTenantId.Value);
            }
            else if (normalizedScopeOverride is "all_tenants" or "all" or "global")
            {
                tenantBinding = TenantBinding.Platform();
            }
            else
            {
                continue;
            }

            RecordScopeKind recordScope;
            if (RecordScopeNames.TryParse(rp.RecordScope, out var parsedRecordScope))
            {
                recordScope = parsedRecordScope;
            }
            else if (normalizedScopeOverride == "own")
            {
                recordScope = RecordScopeKind.Own;
            }
            else if (isSystemProtectedAdmin || ar.Role.IsTenantSuperAdmin)
            {
                recordScope = RecordScopeKind.TenantAll;
            }
            else
            {
                recordScope = RecordScopeKind.None;
            }

            if (recordScope != RecordScopeKind.None)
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

                boundGrants.Add(
                    new BoundGrant(
                        ActionCode: code,
                        TenantBinding: tenantBinding,
                        RecordScope: recordScope,
                        OrgConstraints: OrgConstraintSet.Unrestricted,
                        ResourceConstraints: ResourceConstraintSet.Unrestricted,
                        Provenance: new GrantProvenance(
                            SourceKind: isSystemProtectedAdmin
                                ? GrantSourceKind.SystemProtectedAdmin
                                : GrantSourceKind.RolePermission,
                            SourceId: ar.RoleId,
                            SourceLabel: ar.Role.Code,
                            SourceTenantId: grantTenantId,
                            ExpiresAtUtc: ar.ExpiresAt
                        ),
                        CeilingApplied: false,
                        AllowsRestrictedResourceOverride: isSystemProtectedAdmin
                            || string.Equals(
                                code,
                                "crm.pipelines.restricted.override",
                                StringComparison.OrdinalIgnoreCase
                            )
                    )
                );
            }
        }

        return (permissionRecordScopes, boundGrants);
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
