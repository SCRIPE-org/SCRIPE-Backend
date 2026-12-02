using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="AdminLandingResolutionService"/> verifying target authorization, features, and context eligibility.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    private readonly record struct ResolvedTargetInfo(
        string TargetKind,
        string Route,
        string? WorkspaceKey,
        bool WasFallbackApplied = false,
        string? FallbackReason = null
    );

    private static bool TryResolveTarget(
        string? rawTarget,
        MenuAccessEvaluationResult evaluation,
        bool isTenantContext,
        bool allowHubAndDefault,
        out ResolvedTargetInfo resolved,
        out string? failureReason,
        bool isSuperAdminImmune = false,
        Guid? effectiveTenantId = null,
        Guid? adminId = null,
        bool isImpersonating = false,
        AdminLandingResolutionService? telemetryService = null
    )
    {
        resolved = default;
        failureReason = null;

        if (!LandingTargetParser.TryParse(rawTarget, out var parsed))
        {
            failureReason = "target_unavailable";
            return false;
        }

        switch (parsed.Kind)
        {
            case LandingTargetKind.Default:
                failureReason = allowHubAndDefault ? null : "target_unavailable";
                return false;

            case LandingTargetKind.Hub:
                if (!allowHubAndDefault)
                {
                    failureReason = "target_unavailable";
                    return false;
                }

                resolved = new ResolvedTargetInfo("hub", "/hub", null);
                return true;

            case LandingTargetKind.Overview:
                var hasOverview = evaluation.AuthorizedRoutes.Any(r =>
                    string.Equals(r, "/overview", StringComparison.OrdinalIgnoreCase)
                );
                if (!hasOverview)
                {
                    var overviewDesc = evaluation.RouteDescriptors.FirstOrDefault(d =>
                        string.Equals(d.Route, "/overview", StringComparison.OrdinalIgnoreCase)
                    );
                    failureReason = MapDescriptorFailureReason(overviewDesc?.AccessState);
                    return false;
                }

                var overviewWsKey = evaluation
                    .Workspaces.FirstOrDefault(w =>
                        w.Workspace.Type == WorkspaceType.Admin && w.IsIncludedInRail && !w.IsLocked
                    )
                    ?.Workspace.Key;
                resolved = new ResolvedTargetInfo("overview", "/overview", overviewWsKey);
                return true;

            case LandingTargetKind.Workspace:
                return TryResolveWorkspaceTarget(
                    parsed.Key!,
                    evaluation,
                    isTenantContext,
                    out resolved,
                    out failureReason,
                    isSuperAdminImmune,
                    effectiveTenantId,
                    adminId,
                    isImpersonating,
                    telemetryService
                );

            case LandingTargetKind.MenuItem:
                return TryResolveMenuItemTarget(
                    parsed.Key!,
                    evaluation,
                    out resolved,
                    out failureReason
                );

            default:
                failureReason = "target_unavailable";
                return false;
        }
    }

    private static bool TryResolveWorkspaceTarget(
        string key,
        MenuAccessEvaluationResult evaluation,
        bool isTenantContext,
        out ResolvedTargetInfo resolved,
        out string? failureReason,
        bool isSuperAdminImmune = false,
        Guid? effectiveTenantId = null,
        Guid? adminId = null,
        bool isImpersonating = false,
        AdminLandingResolutionService? telemetryService = null
    )
    {
        resolved = default;
        var wsEval = evaluation.Workspaces.FirstOrDefault(w =>
            string.Equals(w.Workspace.Key, key, StringComparison.OrdinalIgnoreCase)
        );
        if (wsEval is null || wsEval.Workspace.IsDeleted || !wsEval.Workspace.IsEnabled)
        {
            failureReason = "target_unavailable";
            return false;
        }

        if (wsEval.IsLocked)
        {
            failureReason =
                wsEval.LockReason == "TenantContextRequired"
                    ? "target_wrong_context"
                    : "target_locked";
            return false;
        }

        if (!wsEval.IsIncludedInRail || wsEval.AccessibleVisibleItemCount <= 0)
        {
            var contextOk =
                wsEval.Workspace.ContextScope == WorkspaceContextScope.Both
                || (
                    isTenantContext
                    && wsEval.Workspace.ContextScope == WorkspaceContextScope.TenantOnly
                )
                || (
                    !isTenantContext
                    && wsEval.Workspace.ContextScope == WorkspaceContextScope.PlatformOnly
                );
            failureReason = contextOk ? "target_unauthorized" : "target_wrong_context";
            return false;
        }

        var entry = telemetryService is not null
            ? telemetryService.ResolveWorkspaceEntry(
                wsEval,
                evaluation,
                isTenantContext,
                isSuperAdminImmune,
                includeCandidateTrace: false,
                adminId: adminId,
                effectiveTenantId: effectiveTenantId,
                isImpersonating: isImpersonating,
                recordTelemetry: true
            )
            : ComputeWorkspaceEntry(
                wsEval,
                evaluation,
                isTenantContext,
                isSuperAdminImmune,
                includeCandidateTrace: false,
                effectiveTenantId: effectiveTenantId
            );

        if (string.IsNullOrWhiteSpace(entry.EffectiveHomeRoute))
        {
            failureReason = "target_unavailable";
            return false;
        }

        if (string.Equals(entry.EffectiveHomeRoute, "/hub", StringComparison.OrdinalIgnoreCase))
        {
            failureReason = null;
            resolved = new ResolvedTargetInfo(
                "hub",
                "/hub",
                null,
                entry.WasFallbackApplied,
                entry.FallbackReason
            );
            return true;
        }

        failureReason = null;
        resolved = new ResolvedTargetInfo(
            "workspace",
            entry.EffectiveHomeRoute,
            wsEval.Workspace.Key,
            entry.WasFallbackApplied,
            entry.FallbackReason
        );
        return true;
    }

    private static bool TryResolveMenuItemTarget(
        string slug,
        MenuAccessEvaluationResult evaluation,
        out ResolvedTargetInfo resolved,
        out string? failureReason
    )
    {
        resolved = default;
        var evaluated = evaluation.AllEvaluatedItems.FirstOrDefault(e =>
            string.Equals(e.Item.Slug, slug, StringComparison.OrdinalIgnoreCase)
        );
        if (evaluated is null)
        {
            var slugIsActive =
                evaluation.ActiveMenuSlugs is not null && evaluation.ActiveMenuSlugs.Contains(slug);
            failureReason = slugIsActive ? "target_unauthorized" : "target_unavailable";
            return false;
        }

        if (evaluated.AccessState != MenuAccessState.Authorized)
        {
            failureReason = MapDescriptorFailureReason(evaluated.AccessState);
            return false;
        }

        if (
            evaluated.IsHiddenInSidebar
            || string.IsNullOrWhiteSpace(evaluated.NormalizedRoute)
            || !LandingTargetValidator.IsValidInternalLeafHref(evaluated.Item.Href)
        )
        {
            failureReason = "target_unavailable";
            return false;
        }

        if (
            evaluated.OwningWorkspace is not null
            && (
                !evaluation.WorkspaceById.TryGetValue(evaluated.OwningWorkspace.Id, out var ows)
                || !ows.IsIncludedInRail
                || ows.IsLocked
            )
        )
        {
            failureReason = ows?.IsLocked == true ? "target_locked" : "target_unauthorized";
            return false;
        }

        failureReason = null;
        resolved = new ResolvedTargetInfo(
            "menu",
            evaluated.NormalizedRoute,
            evaluated.OwningWorkspaceKey
        );
        return true;
    }

    private static string MapDescriptorFailureReason(string? accessState) =>
        accessState switch
        {
            MenuAccessState.FeatureDisabled => "target_locked",
            MenuAccessState.TenantContextRequired or MenuAccessState.PlatformContextRequired =>
                "target_wrong_context",
            _ => "target_unauthorized",
        };
}
