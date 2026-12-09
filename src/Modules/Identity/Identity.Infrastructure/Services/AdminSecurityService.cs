using Core.Application.Abstractions;
using Core.Application.Authorization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Service for extracting security-related data from admin roles for token generation.
/// Centralizes logic that was previously duplicated across auth handlers.
/// </summary>
public sealed class AdminSecurityService : IAdminSecurityService
{
    /// <inheritdoc />
    public TokenGenerationModel ExtractTokenData(Admin admin)
    {
        var now = DateTime.UtcNow;

        // Defensive active/non-deleted/unexpired filter matching GetWithRolesAsync projection so both
        // DB-loaded projections and synthetic in-memory Admin graphs honor identical security invariants.
        var activeRoles = admin
            .AdminRoles.Where(ar =>
                ar.IsActive
                && !ar.IsDeleted
                && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                && ar.Role is { IsDeleted: false, IsActive: true }
            )
            .ToList();

        // Extract role codes
        var roles = activeRoles.Select(ar => ar.Role.Code).Distinct().ToList();

        // Preserve role attribution + tenant binding per RolePermission grant before entitlement filtering.
        var entitledGrants = activeRoles
            .SelectMany(ar =>
                ar.Role.RolePermissions.Where(rp =>
                        !rp.IsDeleted && rp.Permission is { IsDeleted: false, IsActive: true }
                    )
                    .Select(rp => (AdminRole: ar, ar.RoleId, RolePermission: rp))
            )
            .ToList();

        // Get primary role using Priority (0 = highest priority; lower number = higher privilege)
        var primaryAdminRole = activeRoles
            .Where(ar => ar.TenantId.HasValue)
            .OrderBy(ar => ar.Role.Priority)
            .ThenBy(ar => ar.Role.Code, StringComparer.Ordinal)
            .FirstOrDefault();

        // Primary source: AdminRole.TenantId (role-scoped tenant)
        // Fallback: Admin.TenantId (for admins created before the TenantId fix)
        var tenantId = primaryAdminRole?.TenantId ?? admin.TenantId;

        var isSystemProtectedAdmin =
            admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null;

        // Defense-in-depth: For tenant-scoped admins, enforce strict tenant entitlement intersection.
        // A tenant-scoped admin cannot possess permissions beyond what their tenant is entitled to.
        // If tenant has no permissions (empty or null), effective permissions evaluate to empty (fail closed).
        if (tenantId.HasValue && !isSystemProtectedAdmin)
        {
            var allowedPermissionIds = admin
                .Tenant?.TenantPermissions?.Where(tp => !tp.IsDeleted && tp.IsActive)
                .Select(tp => tp.PermissionId)
                .ToHashSet()
                ?? [];

            entitledGrants = entitledGrants
                .Where(g =>
                    allowedPermissionIds.Contains(g.RolePermission.PermissionId)
                    && !g.RolePermission.Permission.PlatformOnly
                )
                .ToList();
        }

        var permissionSet = entitledGrants
            .Select(g =>
                $"{g.RolePermission.Permission.Resource}.{g.RolePermission.Permission.Action}"
            )
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (admin.ActiveDelegatedPermissions is { Count: > 0 })
        {
            HashSet<string>? tenantAllowedCodes =
                tenantId.HasValue && !isSystemProtectedAdmin
                    ? (
                        admin
                            .Tenant?.TenantPermissions?.Where(tp =>
                                !tp.IsDeleted
                                && tp.IsActive
                                && tp.Permission != null
                                && !tp.Permission.PlatformOnly
                            )
                            .Select(tp => $"{tp.Permission!.Resource}.{tp.Permission.Action}")
                            .ToHashSet(StringComparer.OrdinalIgnoreCase)
                        ?? []
                    )
                    : null;

            foreach (var delegated in admin.ActiveDelegatedPermissions)
            {
                if (
                    !string.IsNullOrWhiteSpace(delegated)
                    && delegated != "*"
                    && !delegated.EndsWith(".*", StringComparison.Ordinal)
                )
                {
                    var trimmed = delegated.Trim();
                    if (tenantAllowedCodes != null && !tenantAllowedCodes.Contains(trimmed))
                    {
                        continue;
                    }

                    permissionSet.Add(trimmed);
                }
            }
        }

        AdminPermissionCache.RecordDelegationBoundary(admin.Id, admin.NearestDelegationBoundaryUtc);

        var permissions = permissionSet.ToList();

        // For hierarchy path, find highest priority role (lowest numeric Priority) with InheritToChildren = true
        string? hierarchyPath = null;
        var hierarchyRole = activeRoles
            .Where(ar => ar.InheritToChildren && ar.Tenant != null)
            .OrderBy(ar => ar.Role.Priority)
            .ThenBy(ar => ar.Role.Code, StringComparer.Ordinal)
            .FirstOrDefault();

        if (hierarchyRole?.Tenant != null)
        {
            hierarchyPath = hierarchyRole.Tenant.HierarchyPath;
        }

        // Build catalog hints from loaded permissions so dotted resources and permission codes resolve without truncation.
        var codeToResource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var knownResources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in entitledGrants)
        {
            var p = g.RolePermission.Permission;
            if (!string.IsNullOrWhiteSpace(p.Resource))
            {
                var r = p.Resource.Trim().ToLowerInvariant();
                knownResources.Add(r);
                if (!string.IsNullOrWhiteSpace(p.Action))
                {
                    codeToResource[$"{r}.{p.Action.Trim().ToLowerInvariant()}"] = r;
                }
            }
        }

        if (admin.Tenant?.TenantPermissions is not null)
        {
            foreach (
                var tp in admin.Tenant.TenantPermissions.Where(tp =>
                    !tp.IsDeleted && tp.IsActive && tp.Permission is not null
                )
            )
            {
                var p = tp.Permission!;
                if (!string.IsNullOrWhiteSpace(p.Resource))
                {
                    var r = p.Resource.Trim().ToLowerInvariant();
                    knownResources.Add(r);
                    if (!string.IsNullOrWhiteSpace(p.Action))
                    {
                        codeToResource[$"{r}.{p.Action.Trim().ToLowerInvariant()}"] = r;
                    }
                }
            }
        }

        // Multi-role FLS intersection across entitled grants + additive UserGroupRestriction union cap.
        var restrictedFields = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
            entitledGrants.Select(g => new RoleFieldRestrictionGrant(
                g.RoleId,
                g.RolePermission.Permission.Resource,
                g.RolePermission.Permission.Action,
                g.RolePermission.RestrictedFieldsJson
            )),
            admin.GroupRestrictions?.Select(gr => new KeyValuePair<string, string>(
                gr.PermissionCode,
                gr.RestrictedFieldsJson
            )),
            codeToResource,
            knownResources
        );

        // Extract permission scope overrides exclusively from active, entitled RolePermissions.
        // Treat null/empty ScopeOverride as rank 2 ("own_tenant") matching TenantMembershipContextResolver,
        // so combining an explicit "own" role with an unrestricted (null) role never clamps to "own".
        var winningScopes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var rp in entitledGrants.Select(g => g.RolePermission))
        {
            var code =
                $"{rp.Permission.Resource.ToLowerInvariant()}.{rp.Permission.Action.ToLowerInvariant()}";
            var candidate = string.IsNullOrWhiteSpace(rp.ScopeOverride)
                ? null
                : rp.ScopeOverride.Trim();

            if (!winningScopes.TryGetValue(code, out var existing))
            {
                winningScopes[code] = candidate;
                continue;
            }

            var candidateRank = GetScopeRank(candidate);
            var existingRank = GetScopeRank(existing);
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

        // Build indivisible 8-tuple BoundGrants preserving each AdminRole's exact TenantBinding,
        // RecordScope, and provenance (Theorem 1 Non-Escalation: never flatten across tenant boundaries).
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
                // Tenantless non-protected role without explicit tenant binding fails closed.
                continue;
            }

            // Resolve explicit RecordScope; fall back to legacy ScopeOverride="own" -> RecordScopeKind.Own;
            // default for tenant-super-admin / system-protected / non-explicit roles is handled cleanly:
            // explicit RecordScope takes precedence, legacy ScopeOverride="own" maps to Own.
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
                // When RecordScope is null on a non-override role permission, record null in
                // PermissionRecordScopes so domain policies apply tenant OWD defaults, while
                // keeping BoundGrant at Own (fail-closed) unless explicitly granted broader scope.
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

        return new TokenGenerationModel(
            Roles: roles,
            Permissions: permissions,
            TenantId: tenantId,
            HierarchyPath: hierarchyPath,
            RestrictedFields: restrictedFields,
            PermissionScopes: permissionScopes,
            IsSystemProtectedAdmin: admin.IsProtected
                && admin.IsSuperAdmin
                && admin.TenantId == null,
            PermissionRecordScopes: permissionRecordScopes,
            BoundGrants: boundGrants
        );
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
