using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial helper methods for <see cref="AdminLandingResolutionService"/> resolving Tiers 3–6
/// (RoleDefault, WorkspaceHome, FirstAuthorizedLeaf, and HubFallback) per workspace.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    private static WorkspaceEntryResolutionResult ResolveWorkspaceEntryLowerTiers(
        EvaluatedWorkspace wsEval,
        MenuAccessEvaluationResult evaluation,
        bool hasTenantContext,
        bool isSuperAdminImmune,
        bool includeCandidateTrace,
        IReadOnlyList<RoleWorkspaceEntryPolicy> wsPolicies,
        IReadOnlyDictionary<Guid, Role> roleById,
        IReadOnlyDictionary<Guid, EvaluatedMenuItem> itemByIdAll,
        bool enforcedInvalid,
        string? enforcedFailureReason,
        string? enforcedAttempted,
        List<WorkspaceEntryCandidateTraceDto>? enforcedTraces,
        bool prefFallback,
        string? prefFailureReason,
        string? prefAttempted
    )
    {
        // Tier 3: Non-Enforced RoleDefault RoleWorkspaceEntryPolicy (Super Admins remain immune)
        var (defaultWinner, defaultInvalid, defaultFailureReason, defaultAttempted, defaultTraces) =
            EvaluateRoleWorkspacePolicies(
                wsEval,
                wsPolicies,
                roleById,
                itemByIdAll,
                enforcedOnly: false,
                isSuperAdminImmune,
                includeCandidateTrace
            );

        var allTraces = includeCandidateTrace
            ? ConcatTraces(enforcedTraces, defaultTraces)
            : Array.Empty<WorkspaceEntryCandidateTraceDto>();

        if (defaultWinner is not null)
        {
            var (labelEn, labelAr) = ResolveEffectiveLeafLabels(
                defaultWinner.Leaf.Item,
                evaluation.OverridesByMenuItemId
            );
            var hadFallback = enforcedInvalid || prefFallback || defaultInvalid;
            var fallbackReason = enforcedFailureReason ?? prefFailureReason ?? defaultFailureReason;
            var attempted = enforcedAttempted ?? prefAttempted ?? defaultAttempted;

            return new WorkspaceEntryResolutionResult(
                wsEval.Workspace.Key,
                defaultWinner.Leaf.NormalizedRoute,
                "RoleDefault",
                defaultWinner.Leaf.Item.Slug,
                labelEn,
                labelAr,
                false,
                null,
                defaultWinner.Role.Code,
                hadFallback ? attempted : FormatMenuTargetToken(defaultWinner.Leaf.Item.Slug),
                hadFallback,
                fallbackReason,
                allTraces
            );
        }

        // Tiers 4 & 5: Workspace HomeRoute / PlatformHomeRoute -> First Authorized Visible Leaf
        var combinedFallback = enforcedInvalid || prefFallback || defaultInvalid;
        var combinedFailureReason = enforcedFailureReason
            ?? prefFailureReason
            ?? defaultFailureReason;
        var combinedAttempted = enforcedAttempted ?? prefAttempted ?? defaultAttempted;

        var orderedVisible = MenuAccessEvaluator.OrderItemsInCanonicalTreeOrder(
            wsEval.SidebarVisibleItems,
            overrides: evaluation.OverridesByMenuItemId,
            ancestorLookup: wsEval.AllEvaluatedItems
        );

        var configured = hasTenantContext
            ? wsEval.Workspace.HomeRoute
            : (wsEval.EffectivePlatformHomeRoute ?? wsEval.Workspace.HomeRoute);
        var normalizedConfigured = MenuAccessEvaluator.NormalizeRoute(configured);

        if (!string.IsNullOrWhiteSpace(normalizedConfigured))
        {
            var homeLeaf = orderedVisible.FirstOrDefault(e =>
                IsEligibleEntryLeaf(e, wsEval.Workspace.Id)
                && string.Equals(
                    e.NormalizedRoute,
                    normalizedConfigured,
                    StringComparison.OrdinalIgnoreCase
                )
            );
            if (homeLeaf is not null)
            {
                var (labelEn, labelAr) = ResolveEffectiveLeafLabels(
                    homeLeaf.Item,
                    evaluation.OverridesByMenuItemId
                );
                return new WorkspaceEntryResolutionResult(
                    wsEval.Workspace.Key,
                    normalizedConfigured,
                    "WorkspaceHome",
                    homeLeaf.Item.Slug,
                    labelEn,
                    labelAr,
                    false,
                    null,
                    null,
                    combinedAttempted,
                    combinedFallback,
                    combinedFailureReason,
                    allTraces
                );
            }
        }

        var firstLeaf = orderedVisible.FirstOrDefault(e =>
            IsEligibleEntryLeaf(e, wsEval.Workspace.Id)
        );
        if (firstLeaf is not null)
        {
            var (labelEn, labelAr) = ResolveEffectiveLeafLabels(
                firstLeaf.Item,
                evaluation.OverridesByMenuItemId
            );
            return new WorkspaceEntryResolutionResult(
                wsEval.Workspace.Key,
                firstLeaf.NormalizedRoute,
                "FirstAuthorizedLeaf",
                firstLeaf.Item.Slug,
                labelEn,
                labelAr,
                false,
                null,
                null,
                combinedAttempted,
                combinedFallback,
                combinedFailureReason,
                allTraces
            );
        }

        // Tier 6: /hub fallback when unlocked rail workspace has zero valid static leaves
        return new WorkspaceEntryResolutionResult(
            wsEval.Workspace.Key,
            "/hub",
            "HubFallback",
            null,
            null,
            null,
            false,
            null,
            null,
            combinedAttempted,
            true,
            combinedFailureReason ?? "no_authorized_leaf",
            allTraces
        );
    }
}
