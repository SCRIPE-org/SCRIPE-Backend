using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Permission-scope widening and intersection helpers for
/// <see cref="TenantMembershipContextResolver"/>.
/// </summary>
public sealed partial class TenantMembershipContextResolver
{
    private IDisposable BeginIdentityResolution(string operation) =>
        _rlsElevation?.Begin(RlsElevationReason.IdentityResolution, operation)
        ?? RlsElevationScope.BeginAmbient(RlsElevationReason.IdentityResolution, operation);

    private async Task<TenantMembershipSecurityContext> ResolveExplicitRoleAsync(
        string effectiveRoleCode,
        Guid targetTenantId,
        IReadOnlyDictionary<Guid, string> allowedByPermissionId,
        IReadOnlyList<KeyValuePair<string, string>> groupRestrictions,
        IReadOnlyDictionary<string, string> codeToResource,
        IReadOnlySet<string> knownResources,
        CancellationToken ct
    )
    {
        if (ExcludedPlatformSuperAdminCodes.Contains(effectiveRoleCode))
        {
            return EmptyContext();
        }

        var role = await _db
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r =>
                !r.IsDeleted
                && r.IsActive
                && r.Code == effectiveRoleCode
                && (r.TenantId == targetTenantId || (r.TenantId == null && r.IsSystem))
            )
            .OrderBy(r => r.TenantId == targetTenantId ? 0 : 1)
            .Select(r => new
            {
                r.Id,
                r.Code,
                r.IsTenantSuperAdmin,
                PermissionGrants = r
                    .RolePermissions.Where(rp =>
                        !rp.IsDeleted
                        && !rp.Permission.IsDeleted
                        && rp.Permission.IsActive
                        && !rp.Permission.PlatformOnly
                    )
                    .Select(rp => new RolePermissionGrant(
                        r.Id,
                        rp.PermissionId,
                        rp.Permission.Resource,
                        rp.Permission.Action,
                        rp.ScopeOverride,
                        rp.RestrictedFieldsJson,
                        rp.RecordScope,
                        r.Code,
                        r.IsTenantSuperAdmin
                    ))
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

        if (role is null)
        {
            return EmptyContext();
        }

        var (permissions, permissionScopes, restrictedFields, permissionRecordScopes, boundGrants) =
            BuildAllowedSecurityContext(
                role.PermissionGrants,
                targetTenantId,
                allowedByPermissionId,
                groupRestrictions,
                codeToResource,
                knownResources
            );

        return new TenantMembershipSecurityContext(
            [role.Code],
            permissions,
            permissionScopes,
            restrictedFields,
            permissionRecordScopes,
            boundGrants
        );
    }

    private static TenantMembershipSecurityContext EmptyContext() =>
        new(
            Array.Empty<string>(),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            Array.Empty<BoundGrant>()
        );

    private static (
        HashSet<string> Permissions,
        Dictionary<string, string> PermissionScopes,
        Dictionary<string, List<string>> RestrictedFields,
        Dictionary<string, string> PermissionRecordScopes,
        List<BoundGrant> BoundGrants
    ) BuildAllowedSecurityContext(
        IEnumerable<RolePermissionGrant> grants,
        Guid targetTenantId,
        IReadOnlyDictionary<Guid, string> allowedByPermissionId,
        IReadOnlyList<KeyValuePair<string, string>> groupRestrictions,
        IReadOnlyDictionary<string, string> codeToResource,
        IReadOnlySet<string> knownResources
    )
    {
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var winningScopes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var permissionRecordScopes = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase
        );
        var boundGrants = new List<BoundGrant>();
        var flsGrants = new List<RoleFieldRestrictionGrant>();

        foreach (var grant in grants)
        {
            if (!allowedByPermissionId.TryGetValue(grant.PermissionId, out var code))
            {
                continue;
            }

            permissions.Add(code);
            flsGrants.Add(
                new RoleFieldRestrictionGrant(
                    grant.RoleId,
                    grant.Resource,
                    grant.Action,
                    grant.RestrictedFieldsJson
                )
            );

            var candidate = string.IsNullOrWhiteSpace(grant.ScopeOverride)
                ? null
                : grant.ScopeOverride.Trim();

            var recordScope = RecordScopeKind.None;
            if (RecordScopeNames.TryParse(grant.RecordScope, out var parsedRs))
            {
                recordScope = parsedRs;
            }
            else if (grant.IsTenantSuperAdmin)
            {
                recordScope = RecordScopeKind.TenantAll;
            }
            else if (string.Equals(candidate, "own", StringComparison.OrdinalIgnoreCase))
            {
                recordScope = RecordScopeKind.Own;
            }

            if (recordScope != RecordScopeKind.None)
            {
                var canonicalRs = RecordScopeNames.ToCanonicalString(recordScope);
                if (
                    !permissionRecordScopes.TryGetValue(code, out var existingRsRaw)
                    || (
                        RecordScopeNames.TryParse(existingRsRaw, out var existingRs)
                        && BoundGrantEvaluator.ScopeDominates(recordScope, existingRs)
                    )
                )
                {
                    permissionRecordScopes[code] = canonicalRs;
                }

                boundGrants.Add(
                    new BoundGrant(
                        ActionCode: code,
                        TenantBinding: TenantBinding.Membership(targetTenantId),
                        RecordScope: recordScope,
                        OrgConstraints: OrgConstraintSet.Unrestricted,
                        ResourceConstraints: ResourceConstraintSet.Unrestricted,
                        Provenance: new GrantProvenance(
                            SourceKind: GrantSourceKind.TenantMembership,
                            SourceId: grant.RoleId,
                            SourceLabel: grant.RoleCode ?? "MEMBERSHIP_ROLE",
                            SourceTenantId: targetTenantId
                        ),
                        CeilingApplied: true,
                        AllowsRestrictedResourceOverride: false
                    )
                );
            }

            if (!winningScopes.TryGetValue(code, out var existing))
            {
                winningScopes[code] = candidate;
                continue;
            }

            var candidateRank = ScopeRank(candidate);
            var existingRank = ScopeRank(existing);
            if (
                candidateRank > existingRank
                || (candidateRank == existingRank && candidate is null && existing is not null)
            )
            {
                winningScopes[code] = candidate;
            }
        }

        var permissionScopes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, scope) in winningScopes)
        {
            if (!string.IsNullOrWhiteSpace(scope))
            {
                permissionScopes[code] = scope;
            }
        }

        var restrictedFields = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            flsGrants,
            groupRestrictions,
            codeToResource,
            knownResources
        );

        return (
            permissions,
            permissionScopes,
            restrictedFields,
            permissionRecordScopes,
            boundGrants
        );
    }

    private static int ScopeRank(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
        {
            // An active role without ScopeOverride grants unrestricted access within target tenant.
            return 2;
        }

        return scope.Trim().ToLowerInvariant() switch
        {
            "own" => 1,
            "own_tenant" => 2,
            "hierarchy" or "context_tenant" => 3,
            "all" or "all_tenants" or "global" => 4,
            _ => 0,
        };
    }

    private sealed record RolePermissionGrant(
        Guid RoleId,
        Guid PermissionId,
        string Resource,
        string Action,
        string? ScopeOverride,
        string? RestrictedFieldsJson,
        string? RecordScope = null,
        string? RoleCode = null,
        bool IsTenantSuperAdmin = false
    );
}
