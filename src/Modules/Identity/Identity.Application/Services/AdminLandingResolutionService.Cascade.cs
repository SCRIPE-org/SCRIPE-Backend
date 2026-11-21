using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="AdminLandingResolutionService"/> executing the 6-tier landing cascade.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    private LandingResolutionDto ResolveCascade(
        MenuAccessEvaluationResult evaluation,
        IReadOnlyList<Role> scopedRoles,
        Guid? effectiveTenantId,
        bool isPlatformSuperAdmin,
        bool isTenantSuperAdminInContext,
        string? activePreferenceTarget,
        string? redirectPath,
        bool mustChangePassword,
        string? subscriptionStatus,
        List<LandingResolutionCandidateTraceDto>? traces
    )
    {
        var isTenantContext = effectiveTenantId.HasValue;

        // Tier 0: Mandatory Auth & Billing Gates
        if (mustChangePassword)
            return new LandingResolutionDto(
                "gate",
                "/change-password",
                null,
                "MustChangePassword",
                true,
                null
            );

        if (string.Equals(subscriptionStatus, "PendingPayment", StringComparison.OrdinalIgnoreCase))
            return new LandingResolutionDto(
                "gate",
                "/activate-workspace",
                null,
                "PendingPayment",
                true,
                null
            );

        // Tier 1: Authorized Explicit Deep Link (?redirect=) — beats Tier 2 IsLandingEnforced
        if (!string.IsNullOrWhiteSpace(redirectPath))
        {
            if (TryResolveDeepLink(redirectPath, evaluation, out var deepRoute, out var deepWs))
            {
                return new LandingResolutionDto(
                    "deep_link",
                    deepRoute,
                    deepWs,
                    "ExplicitDeepLink",
                    false,
                    null
                );
            }

            DeepLinksRejectedCounter.Add(
                1,
                new KeyValuePair<string, object?>(
                    "context_type",
                    isTenantContext ? "tenant" : "platform"
                )
            );
        }

        // Tier 2: Enforced Role Landing (Platform & Tenant Super Admins are immune)
        var (enforcedWinner, skippedRoleFallback, skippedRoleReason) = SelectBestRoleCandidate(
            scopedRoles,
            evaluation,
            isTenantContext,
            enforcedOnly: true,
            isSuperAdminImmune: isPlatformSuperAdmin || isTenantSuperAdminInContext,
            traces
        );

        if (enforcedWinner is not null)
        {
            return new LandingResolutionDto(
                enforcedWinner.TargetKind,
                enforcedWinner.Route,
                enforcedWinner.WorkspaceKey,
                "RoleEnforced",
                IsEnforced: true,
                EnforcingRoleName: enforcedWinner.Role.NameEn,
                WasFallbackApplied: skippedRoleFallback,
                FallbackReason: skippedRoleReason
            );
        }

        // Tier 3: Admin Personal Startup Preference
        var prefFallbackActive = false;
        string? prefFallbackReason = null;
        if (
            !string.IsNullOrWhiteSpace(activePreferenceTarget)
            && !string.Equals(activePreferenceTarget, "default", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (
                TryResolveTarget(
                    activePreferenceTarget,
                    evaluation,
                    isTenantContext,
                    true,
                    out var prefResolved,
                    out prefFallbackReason
                )
            )
            {
                return new LandingResolutionDto(
                    prefResolved.TargetKind,
                    prefResolved.Route,
                    prefResolved.WorkspaceKey,
                    "AdminPreference",
                    false,
                    null,
                    skippedRoleFallback,
                    skippedRoleReason
                );
            }

            prefFallbackActive = true;
        }

        // Tier 4: Super Admin Overview OR Deterministic Winning Role Default
        if (isPlatformSuperAdmin || isTenantSuperAdminInContext)
        {
            if (
                TryResolveTarget(
                    "overview",
                    evaluation,
                    isTenantContext,
                    false,
                    out var overviewResolved,
                    out _
                )
            )
            {
                return new LandingResolutionDto(
                    overviewResolved.TargetKind,
                    overviewResolved.Route,
                    overviewResolved.WorkspaceKey,
                    "SuperAdminOverview",
                    false,
                    null,
                    prefFallbackActive,
                    prefFallbackReason
                );
            }
        }
        else
        {
            var (defaultWinner, defaultRoleFallback, defaultRoleReason) = SelectBestRoleCandidate(
                scopedRoles,
                evaluation,
                isTenantContext,
                enforcedOnly: false,
                isSuperAdminImmune: false,
                traces
            );

            if (defaultWinner is not null)
            {
                var fallbackApplied =
                    prefFallbackActive || skippedRoleFallback || defaultRoleFallback;
                var reason = prefFallbackReason ?? skippedRoleReason ?? defaultRoleReason;
                return new LandingResolutionDto(
                    defaultWinner.TargetKind,
                    defaultWinner.Route,
                    defaultWinner.WorkspaceKey,
                    "RoleDefault",
                    false,
                    null,
                    fallbackApplied,
                    reason
                );
            }

            if (!prefFallbackActive && defaultRoleFallback)
            {
                prefFallbackActive = true;
                prefFallbackReason = defaultRoleReason;
            }
        }

        // Tier 5: Unlocked Operational Workspace Cardinality Fallback
        return ResolveCardinalityFallback(
            evaluation,
            isTenantContext,
            prefFallbackActive || skippedRoleFallback,
            prefFallbackReason ?? skippedRoleReason
        );
    }
}
