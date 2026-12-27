using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Menu;
using Identity.Application.DTOs.User;
using DomainUser = Identity.Domain.Entities.User;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Queries.User;

/// <summary>
/// Tenant-scope, hierarchy drill-down, and cross-tenant membership context resolution helpers
/// for <see cref="GetUserEffectiveLandingQueryHandler"/>.
/// </summary>
public sealed partial class GetUserEffectiveLandingQueryHandler
{
    private const string DrillDownPermission = "tenants.drill_down";

    private sealed record TargetContextEvaluation(
        bool IsMembershipContext,
        IReadOnlyList<string> Permissions,
        bool IsSuperUser,
        bool IsSystemProtectedUser
    );

    private async Task<
        Result<(Guid? EffectiveTenantId, IReadOnlyList<Guid>? AccessibleTenantIds)>
    > ResolveEffectiveTenantForCallerAsync(
        DomainUser user,
        GetUserEffectiveLandingQuery request,
        CancellationToken ct
    )
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.view",
            ct
        );

        if (accessibleTenantIds is not null)
        {
            if (accessibleTenantIds.Count == 0)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

            var userTenantIds = user
                .UserRoles.Where(ar => !ar.IsDeleted && ar.TenantId.HasValue)
                .Select(ar => ar.TenantId!.Value)
                .ToList();
            if (user.TenantId.HasValue && !userTenantIds.Contains(user.TenantId.Value))
                userTenantIds.Add(user.TenantId.Value);

            if (userTenantIds.Count == 0 || !userTenantIds.Any(accessibleTenantIds.Contains))
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        Guid? effectiveTenantId = user.TenantId;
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
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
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
            // caller omits ?tenantContextId= on a multi-tenant or platform-homed user.
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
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
        DomainUser user,
        Guid? effectiveTenantId,
        TokenGenerationModel tokenData,
        CancellationToken ct
    )
    {
        if (!effectiveTenantId.HasValue || user.TenantId == effectiveTenantId.Value)
        {
            return new TargetContextEvaluation(
                IsMembershipContext: false,
                Permissions: tokenData.Permissions,
                IsSuperUser: user.IsSuperUser,
                IsSystemProtectedUser: tokenData.IsSystemProtectedUser
            );
        }

        if (!user.TenantId.HasValue && (user.IsSuperUser || tokenData.IsSystemProtectedUser))
        {
            // Platform super user / protected user drilling down into a target tenant.
            return new TargetContextEvaluation(
                IsMembershipContext: false,
                Permissions: tokenData.Permissions,
                IsSuperUser: user.IsSuperUser,
                IsSystemProtectedUser: tokenData.IsSystemProtectedUser
            );
        }

        if (user.TenantId.HasValue)
        {
            var canDrillDown =
                user.IsSuperUser
                || tokenData.IsSystemProtectedUser
                || tokenData.Permissions.Contains(
                    DrillDownPermission,
                    StringComparer.OrdinalIgnoreCase
                );

            if (
                canDrillDown
                && _tenantHierarchyService is not null
                && await _tenantHierarchyService.IsDescendantOrSameAsync(
                    user.TenantId.Value,
                    effectiveTenantId.Value,
                    ct
                )
            )
            {
                return new TargetContextEvaluation(
                    IsMembershipContext: false,
                    Permissions: tokenData.Permissions,
                    IsSuperUser: user.IsSuperUser,
                    IsSystemProtectedUser: tokenData.IsSystemProtectedUser
                );
            }
        }
        else if (!user.IsSuperUser)
        {
            var now = DateTime.UtcNow;
            var matchingTenantRoles = user
                .UserRoles.Where(ar =>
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
                    user,
                    effectiveTenantId.Value,
                    matchingTenantRoles,
                    tokenData
                );
                return new TargetContextEvaluation(
                    IsMembershipContext: false,
                    Permissions: scopedPermissions,
                    IsSuperUser: false,
                    IsSystemProtectedUser: false
                );
            }
        }

        if (_membershipContextResolver is not null)
        {
            var membershipSecurity = await _membershipContextResolver.ResolveAsync(
                user.Id,
                effectiveTenantId.Value,
                ct
            );
            if (membershipSecurity is not null)
            {
                return new TargetContextEvaluation(
                    IsMembershipContext: true,
                    Permissions: membershipSecurity.Permissions.ToList(),
                    IsSuperUser: false,
                    IsSystemProtectedUser: false
                );
            }

            return new TargetContextEvaluation(
                IsMembershipContext: false,
                Permissions: Array.Empty<string>(),
                IsSuperUser: false,
                IsSystemProtectedUser: false
            );
        }

        if (_membershipRepository is not null)
        {
            var memberships = await _membershipRepository.GetActiveForUserAsync(user.Id, ct);
            if (memberships.Any(m => m.MemberTenantId == effectiveTenantId.Value))
            {
                // Fail-closed when resolver is absent so home-tenant permissions cannot leak.
                return new TargetContextEvaluation(
                    IsMembershipContext: true,
                    Permissions: Array.Empty<string>(),
                    IsSuperUser: false,
                    IsSystemProtectedUser: false
                );
            }
        }

        return new TargetContextEvaluation(
            IsMembershipContext: false,
            Permissions: Array.Empty<string>(),
            IsSuperUser: false,
            IsSystemProtectedUser: false
        );
    }

    private static IReadOnlyList<string> ExtractDirectTenantRolePermissions(
        DomainUser user,
        Guid effectiveTenantId,
        List<Identity.Domain.Entities.UserRole> matchingTenantRoles,
        TokenGenerationModel tokenData
    )
    {
        var hasForeignRolePermissions = user.UserRoles.Any(ar =>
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
