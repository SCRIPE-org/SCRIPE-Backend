using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="AdminLandingResolutionService"/> executing the 6-tier
/// per-workspace entry start-page resolution hierarchy (Tiers 1–2 entry point).
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    internal static bool ComputeIsSuperAdminImmune(
        MenuAccessEvaluationResult evaluation,
        Guid? effectiveTenantId,
        Guid? claimTenantId,
        bool isSuperAdmin,
        bool isSystemProtectedAdmin,
        bool isMembershipContext
    )
    {
        var isPlatformSuperAdmin =
            !isMembershipContext
            && (isSystemProtectedAdmin || (isSuperAdmin && !claimTenantId.HasValue));

        var isTenantSuperAdminInContext =
            !isPlatformSuperAdmin
            && !isMembershipContext
            && effectiveTenantId.HasValue
            && (
                (claimTenantId.HasValue && isSuperAdmin)
                || (evaluation.ScopedRoles ?? []).Any(r => r.IsTenantSuperAdmin)
            );

        return isPlatformSuperAdmin || isTenantSuperAdminInContext;
    }

    internal WorkspaceEntryResolutionResult ResolveWorkspaceEntry(
        EvaluatedWorkspace wsEval,
        MenuAccessEvaluationResult evaluation,
        bool hasTenantContext,
        bool isSuperAdminImmune,
        bool includeCandidateTrace = false,
        Guid? adminId = null,
        Guid? effectiveTenantId = null,
        bool isImpersonating = false,
        bool recordTelemetry = false
    )
    {
        var resolved = ComputeWorkspaceEntry(
            wsEval,
            evaluation,
            hasTenantContext,
            isSuperAdminImmune,
            includeCandidateTrace,
            effectiveTenantId
        );

        if (recordTelemetry && !wsEval.IsLocked && wsEval.IsIncludedInRail)
        {
            var contextKey = AdminWorkspaceEntryPreference.NormalizeContextKey(effectiveTenantId);
            RecordWorkspaceEntryTelemetry(adminId, contextKey, resolved, isImpersonating);
        }

        return resolved;
    }

    internal static WorkspaceEntryResolutionResult ComputeWorkspaceEntry(
        EvaluatedWorkspace wsEval,
        MenuAccessEvaluationResult evaluation,
        bool hasTenantContext,
        bool isSuperAdminImmune,
        bool includeCandidateTrace = false,
        Guid? effectiveTenantId = null
    )
    {
        if (wsEval.IsLocked || !wsEval.IsIncludedInRail)
        {
            return new WorkspaceEntryResolutionResult(
                wsEval.Workspace.Key,
                null,
                null,
                null,
                null,
                null,
                false,
                null,
                null,
                null,
                false,
                null,
                []
            );
        }

        var roleById = (evaluation.ScopedRoles ?? [])
            .Where(r => !r.IsDeleted && r.IsActive)
            .ToDictionary(r => r.Id);

        var wsPolicies = (evaluation.RoleWorkspaceEntryPolicies ?? [])
            .Where(p =>
                !p.IsDeleted
                && p.WorkspaceId == wsEval.Workspace.Id
                && roleById.ContainsKey(p.RoleId)
            )
            .OrderBy(p => roleById[p.RoleId].TenantId.HasValue ? 0 : 1)
            .ThenBy(p => roleById[p.RoleId].Priority)
            .ThenBy(p => roleById[p.RoleId].Code, StringComparer.Ordinal)
            .ThenBy(p => roleById[p.RoleId].Id)
            .ToList();

        var itemByIdAll = evaluation
            .AllEvaluatedItems.GroupBy(e => e.Item.Id)
            .ToDictionary(g => g.Key, g => g.First());

        // Tier 1: Enforced RoleWorkspaceEntryPolicy (Platform & Tenant Super Admins are immune)
        var (
            enforcedWinner,
            enforcedInvalid,
            enforcedFailureReason,
            enforcedAttempted,
            enforcedTraces
        ) = EvaluateRoleWorkspacePolicies(
            wsEval,
            wsPolicies,
            roleById,
            itemByIdAll,
            enforcedOnly: true,
            isSuperAdminImmune,
            includeCandidateTrace
        );

        if (enforcedWinner is not null)
        {
            var (labelEn, labelAr) = ResolveEffectiveLeafLabels(
                enforcedWinner.Leaf.Item,
                evaluation.OverridesByMenuItemId
            );
            var combinedTraces = includeCandidateTrace
                ? BuildTrailingRoleEntryTraces(
                    wsPolicies,
                    roleById,
                    itemByIdAll,
                    enforcedTraces!,
                    enforcedWinner.Role.Code,
                    isSuperAdminImmune
                )
                : Array.Empty<WorkspaceEntryCandidateTraceDto>();

            return new WorkspaceEntryResolutionResult(
                wsEval.Workspace.Key,
                enforcedWinner.Leaf.NormalizedRoute,
                "RoleEnforced",
                enforcedWinner.Leaf.Item.Slug,
                labelEn,
                labelAr,
                true,
                enforcedWinner.Role.NameEn,
                enforcedWinner.Role.Code,
                enforcedInvalid
                    ? enforcedAttempted
                    : FormatMenuTargetToken(enforcedWinner.Leaf.Item.Slug),
                enforcedInvalid,
                enforcedFailureReason,
                combinedTraces
            );
        }

        // Tier 2: Admin Personal Preference (context-scoped AdminWorkspaceEntryPreference)
        var normalizedContextKey = AdminWorkspaceEntryPreference.NormalizeContextKey(
            effectiveTenantId
        );
        var personalPref = (evaluation.AdminWorkspaceEntryPreferences ?? []).FirstOrDefault(p =>
            !p.IsDeleted
            && p.WorkspaceId == wsEval.Workspace.Id
            && string.Equals(p.ContextKey, normalizedContextKey, StringComparison.OrdinalIgnoreCase)
        );

        var prefFallback = false;
        string? prefFailureReason = null;
        string? prefAttempted = null;
        if (personalPref is not null)
        {
            if (
                TryValidateLiveWorkspaceEntryItem(
                    wsEval,
                    personalPref.MenuItemId,
                    personalPref.MenuItem,
                    itemByIdAll,
                    out var prefLeaf,
                    out var failReason,
                    out var attemptedSlug
                )
            )
            {
                var (labelEn, labelAr) = ResolveEffectiveLeafLabels(
                    prefLeaf.Item,
                    evaluation.OverridesByMenuItemId
                );
                var personalTraces = includeCandidateTrace
                    ? BuildTrailingRoleEntryTraces(
                        wsPolicies,
                        roleById,
                        itemByIdAll,
                        enforcedTraces ?? [],
                        null,
                        isSuperAdminImmune,
                        "OverriddenByPersonalPreference"
                    )
                    : Array.Empty<WorkspaceEntryCandidateTraceDto>();

                return new WorkspaceEntryResolutionResult(
                    wsEval.Workspace.Key,
                    prefLeaf.NormalizedRoute,
                    "PersonalOverride",
                    prefLeaf.Item.Slug,
                    labelEn,
                    labelAr,
                    false,
                    null,
                    null,
                    enforcedInvalid ? enforcedAttempted : FormatMenuTargetToken(prefLeaf.Item.Slug),
                    enforcedInvalid,
                    enforcedInvalid ? enforcedFailureReason : null,
                    personalTraces
                );
            }

            prefFallback = true;
            prefFailureReason = failReason;
            prefAttempted = attemptedSlug is not null
                ? FormatMenuTargetToken(attemptedSlug)
                : personalPref.MenuItemId.ToString("D");
        }

        return ResolveWorkspaceEntryLowerTiers(
            wsEval,
            evaluation,
            hasTenantContext,
            isSuperAdminImmune,
            includeCandidateTrace,
            wsPolicies,
            roleById,
            itemByIdAll,
            enforcedInvalid,
            enforcedFailureReason,
            enforcedAttempted,
            enforcedTraces,
            prefFallback,
            prefFailureReason,
            prefAttempted
        );
    }
}
