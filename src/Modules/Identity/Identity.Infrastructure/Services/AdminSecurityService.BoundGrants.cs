using Core.Application.Authorization;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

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
        global::Identity.Domain.Entities.User admin,
        bool isSystemProtectedAdmin,
        IReadOnlyList<(
            UserRole AdminRole,
            Guid RoleId,
            RolePermission RolePermission
        )> entitledGrants
    )
    {
        var boundGrants = new List<BoundGrant>(
            entitledGrants.Count + (admin.ActiveScopeGrants?.Count ?? 0)
        );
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
            else
            {
                // ADR-037 fail-closed: tenantless non-protected roles never synthesize PlatformAll.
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
                RegisterWinningRecordScope(permissionRecordScopes, code, recordScope);

                var orgConstraints = BuildOrgConstraintsForScope(
                    recordScope,
                    grantTenantId,
                    admin.ActiveOperationalScopeGrants
                );

                boundGrants.Add(
                    new BoundGrant(
                        ActionCode: code,
                        TenantBinding: tenantBinding,
                        RecordScope: recordScope,
                        OrgConstraints: orgConstraints,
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

        if (admin.ActiveScopeGrants is { Count: > 0 })
        {
            foreach (var sg in admin.ActiveScopeGrants)
            {
                if (sg.Permission is null)
                {
                    continue;
                }

                var code =
                    $"{sg.Permission.Resource.ToLowerInvariant()}.{sg.Permission.Action.ToLowerInvariant()}";
                var grantTenantId = sg.TenantId ?? admin.TenantId;
                var normalizedScope = string.IsNullOrWhiteSpace(sg.Scope)
                    ? string.Empty
                    : sg.Scope.Trim().ToLowerInvariant();

                TenantBinding tenantBinding;
                if (isSystemProtectedAdmin && normalizedScope is "all" or "all_tenants" or "global")
                {
                    tenantBinding = TenantBinding.Platform();
                }
                else if (
                    grantTenantId.HasValue && normalizedScope is "hierarchy" or "context_tenant"
                )
                {
                    tenantBinding = TenantBinding.Hierarchy(grantTenantId.Value);
                }
                else if (grantTenantId.HasValue)
                {
                    tenantBinding = TenantBinding.Exact(grantTenantId.Value);
                }
                else
                {
                    continue;
                }

                RecordScopeKind recordScope;
                if (RecordScopeNames.TryParse(sg.RecordScope, out var parsedSgScope))
                {
                    recordScope = parsedSgScope;
                }
                else if (normalizedScope == "own")
                {
                    recordScope = RecordScopeKind.Own;
                }
                else
                {
                    continue;
                }

                if (recordScope == RecordScopeKind.None)
                {
                    continue;
                }

                RegisterWinningRecordScope(permissionRecordScopes, code, recordScope);

                var orgConstraints = BuildOrgConstraintsForScope(
                    recordScope,
                    grantTenantId,
                    admin.ActiveOperationalScopeGrants
                );

                boundGrants.Add(
                    new BoundGrant(
                        ActionCode: code,
                        TenantBinding: tenantBinding,
                        RecordScope: recordScope,
                        OrgConstraints: orgConstraints,
                        ResourceConstraints: ResourceConstraintSet.Unrestricted,
                        Provenance: new GrantProvenance(
                            SourceKind: sg.DelegationId.HasValue
                                ? GrantSourceKind.Delegation
                                : GrantSourceKind.ScopeGrant,
                            SourceId: sg.DelegationId ?? sg.Id,
                            SourceLabel: sg.DelegationId.HasValue
                                ? "DELEGATION_SCOPE_GRANT"
                                : "SCOPE_GRANT",
                            SourceTenantId: grantTenantId,
                            ExpiresAtUtc: sg.ExpiresAt,
                            DelegationId: sg.DelegationId
                        ),
                        CeilingApplied: sg.DelegationId.HasValue,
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
}
