using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Menu;
using AdminEntity = Identity.Domain.Entities.Admin;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Tenant-scope, hierarchy drill-down, and cross-tenant membership context resolution helpers
/// for <see cref="GetAdminEffectiveLandingQueryHandler"/>.
/// </summary>
public sealed partial class GetAdminEffectiveLandingQueryHandler
{
    private const string DrillDownPermission = "tenants.drill_down";

    private sealed record TargetContextEvaluation(
        bool IsMembershipContext,
        IReadOnlyList<string> Permissions,
        bool IsSuperAdmin,
        bool IsSystemProtectedAdmin
    );

    private async Task<
        Result<(Guid? EffectiveTenantId, IReadOnlyList<Guid>? AccessibleTenantIds)>
    > ResolveEffectiveTenantForCallerAsync(
        AdminEntity admin,
        GetAdminEffectiveLandingQuery request,
        CancellationToken ct
    )
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.view",
            ct
        );

        if (accessibleTenantIds is not null)
        {
            if (accessibleTenantIds.Count == 0)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

            var adminTenantIds = admin
                .AdminRoles.Where(ar => !ar.IsDeleted && ar.TenantId.HasValue)
                .Select(ar => ar.TenantId!.Value)
                .ToList();
            if (admin.TenantId.HasValue && !adminTenantIds.Contains(admin.TenantId.Value))
                adminTenantIds.Add(admin.TenantId.Value);

            if (adminTenantIds.Count == 0 || !adminTenantIds.Any(accessibleTenantIds.Contains))
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        Guid? effectiveTenantId = admin.TenantId;
        if (!string.IsNullOrWhiteSpace(request.TenantContextId))
        {
            var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantContextId);
            if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }

            if (
                accessibleTenantIds is not null
                && !accessibleTenantIds.Contains(decryptedTenantId.Value)
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            effectiveTenantId = decryptedTenantId.Value;
        }
        else if (
            accessibleTenantIds is not null
            && (
                !effectiveTenantId.HasValue
                || !accessibleTenantIds.Contains(effectiveTenantId.Value)
            )
        )
        {
            // Never expose another tenant's or platform-level diagnostic data when a tenant-scoped
            // caller omits ?tenantContextId= on a multi-tenant or platform-homed admin.
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        return (effectiveTenantId, accessibleTenantIds);
    }

    private static (
        LandingResolutionDto Landing,
        IReadOnlyList<LandingResolutionCandidateTraceDto> RoleCandidates
    ) FilterDiagnosticsForCallerScope(
        LandingResolutionDto landing,
        IReadOnlyList<LandingResolutionCandidateTraceDto> roleCandidates,
        IReadOnlyList<RoleEntity>? scopedRoles,
        IReadOnlyList<Guid>? accessibleTenantIds
    )
    {
        if (accessibleTenantIds is null)
            return (landing, roleCandidates);

        var accessibleSet = accessibleTenantIds.ToHashSet();
        var visibleRoleCodes = (scopedRoles ?? [])
            .Where(r => r.TenantId.HasValue && accessibleSet.Contains(r.TenantId.Value))
            .Select(r => r.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var filteredCandidates = roleCandidates
            .Where(c => c.IsTenantScoped && visibleRoleCodes.Contains(c.RoleCode))
            .ToList();

        var filteredLanding = landing;
        if (landing.IsEnforced && !string.IsNullOrWhiteSpace(landing.EnforcingRoleName))
        {
            var selectedCandidate = roleCandidates.FirstOrDefault(c =>
                string.Equals(c.Outcome, "Selected", StringComparison.OrdinalIgnoreCase)
            );
            if (
                selectedCandidate is null
                || !selectedCandidate.IsTenantScoped
                || !visibleRoleCodes.Contains(selectedCandidate.RoleCode)
            )
            {
                filteredLanding = landing with { EnforcingRoleName = null };
            }
        }

        return (filteredLanding, filteredCandidates);
    }

    private async Task<TargetContextEvaluation> ResolveTargetContextAsync(
        AdminEntity admin,
        Guid? effectiveTenantId,
        TokenGenerationModel tokenData,
        CancellationToken ct
    )
    {
        if (!effectiveTenantId.HasValue || admin.TenantId == effectiveTenantId.Value)
        {
            return new TargetContextEvaluation(
                IsMembershipContext: false,
                Permissions: tokenData.Permissions,
                IsSuperAdmin: admin.IsSuperAdmin,
                IsSystemProtectedAdmin: tokenData.IsSystemProtectedAdmin
            );
        }

        if (!admin.TenantId.HasValue && (admin.IsSuperAdmin || tokenData.IsSystemProtectedAdmin))
        {
            // Platform super admin / protected admin drilling down into a target tenant.
            return new TargetContextEvaluation(
                IsMembershipContext: false,
                Permissions: tokenData.Permissions,
                IsSuperAdmin: admin.IsSuperAdmin,
                IsSystemProtectedAdmin: tokenData.IsSystemProtectedAdmin
            );
        }

        if (admin.TenantId.HasValue)
        {
            var canDrillDown =
                admin.IsSuperAdmin
                || tokenData.IsSystemProtectedAdmin
                || tokenData.Permissions.Contains(
                    DrillDownPermission,
                    StringComparer.OrdinalIgnoreCase
                );

            if (
                canDrillDown
                && _tenantHierarchyService is not null
                && await _tenantHierarchyService.IsDescendantOrSameAsync(
                    admin.TenantId.Value,
                    effectiveTenantId.Value,
                    ct
                )
            )
            {
                return new TargetContextEvaluation(
                    IsMembershipContext: false,
                    Permissions: tokenData.Permissions,
                    IsSuperAdmin: admin.IsSuperAdmin,
                    IsSystemProtectedAdmin: tokenData.IsSystemProtectedAdmin
                );
            }
        }
        else if (!admin.IsSuperAdmin)
        {
            var now = DateTime.UtcNow;
            var matchingTenantRoles = admin
                .AdminRoles.Where(ar =>
                    ar.IsActive
                    && !ar.IsDeleted
                    && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                    && ar.TenantId == effectiveTenantId.Value
                    && (ar.Role is null || ar.Role is { IsDeleted: false, IsActive: true })
                )
                .ToList();

            if (matchingTenantRoles.Count > 0)
            {
                var scopedPermissions = ExtractDirectTenantRolePermissions(
                    admin,
                    effectiveTenantId.Value,
                    matchingTenantRoles,
                    tokenData
                );
                return new TargetContextEvaluation(
                    IsMembershipContext: false,
                    Permissions: scopedPermissions,
                    IsSuperAdmin: false,
                    IsSystemProtectedAdmin: false
                );
            }
        }

        if (_membershipContextResolver is not null)
        {
            var membershipSecurity = await _membershipContextResolver.ResolveAsync(
                admin.Id,
                effectiveTenantId.Value,
                ct
            );
            if (membershipSecurity is not null)
            {
                return new TargetContextEvaluation(
                    IsMembershipContext: true,
                    Permissions: membershipSecurity.Permissions.ToList(),
                    IsSuperAdmin: false,
                    IsSystemProtectedAdmin: false
                );
            }

            return new TargetContextEvaluation(
                IsMembershipContext: false,
                Permissions: Array.Empty<string>(),
                IsSuperAdmin: false,
                IsSystemProtectedAdmin: false
            );
        }

        if (_membershipRepository is not null)
        {
            var memberships = await _membershipRepository.GetActiveForAdminAsync(admin.Id, ct);
            if (memberships.Any(m => m.MemberTenantId == effectiveTenantId.Value))
            {
                // Fail-closed when resolver is absent so home-tenant permissions cannot leak.
                return new TargetContextEvaluation(
                    IsMembershipContext: true,
                    Permissions: Array.Empty<string>(),
                    IsSuperAdmin: false,
                    IsSystemProtectedAdmin: false
                );
            }
        }

        return new TargetContextEvaluation(
            IsMembershipContext: false,
            Permissions: Array.Empty<string>(),
            IsSuperAdmin: false,
            IsSystemProtectedAdmin: false
        );
    }

    private static IReadOnlyList<string> ExtractDirectTenantRolePermissions(
        AdminEntity admin,
        Guid effectiveTenantId,
        List<Identity.Domain.Entities.AdminRole> matchingTenantRoles,
        TokenGenerationModel tokenData
    )
    {
        var hasForeignRolePermissions = admin.AdminRoles.Any(ar =>
            ar.TenantId.HasValue
            && ar.TenantId.Value != effectiveTenantId
            && ar.Role?.RolePermissions is { Count: > 0 }
        );

        var matchingRolePermissions = matchingTenantRoles
            .SelectMany(ar => ar.Role?.RolePermissions ?? [])
            .Where(rp => !rp.IsDeleted && rp.Permission is not null)
            .Select(rp => $"{rp.Permission!.Resource}.{rp.Permission.Action}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return matchingRolePermissions.Count > 0 || hasForeignRolePermissions
            ? matchingRolePermissions
            : tokenData.Permissions;
    }
}
