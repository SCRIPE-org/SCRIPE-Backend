using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="AdminLandingResolutionService"/> handling Tier 1 deep-link validation and Tier 5 fallback.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    private static readonly HashSet<string> DisallowedDeepLinkRoutes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "/",
        "/login",
        "/change-password",
        "/activate-workspace",
        "/not-authorized",
        "/api",
    };

    /// <summary>
    /// Computes context-aware, authorization-verified effective home route for a workspace group.
    /// Returns the configured <c>HomeRoute</c> (or <c>PlatformHomeRoute</c> in platform context)
    /// only when it is authorized and visible in the sidebar; otherwise walks visible authorized items
    /// in canonical sidebar tree <c>SortOrder</c> and returns the first valid leaf route, or <c>null</c>.
    /// </summary>
    /// <param name="wsEval">Evaluated workspace access projection.</param>
    /// <param name="hasTenantContext">Whether a tenant context is currently active.</param>
    /// <param name="overrides">Optional active tenant/user menu overrides controlling sort order and parent grouping.</param>
    /// <returns>Normalized effective home route, or <c>null</c> when locked or no valid leaf exists.</returns>
    public static string? ComputeEffectiveHomeRoute(
        EvaluatedWorkspace wsEval,
        bool hasTenantContext,
        IReadOnlyDictionary<Guid, TenantMenuOverride>? overrides = null
    )
    {
        if (wsEval.IsLocked)
        {
            return null;
        }

        var orderedVisible = MenuAccessEvaluator.OrderItemsInCanonicalTreeOrder(
            wsEval.SidebarVisibleItems,
            overrides: overrides,
            ancestorLookup: wsEval.AllEvaluatedItems
        );

        var configured = hasTenantContext
            ? wsEval.Workspace.HomeRoute
            : (wsEval.EffectivePlatformHomeRoute ?? wsEval.Workspace.HomeRoute);

        var normalizedConfigured = MenuAccessEvaluator.NormalizeRoute(configured);
        if (!string.IsNullOrWhiteSpace(normalizedConfigured))
        {
            var isConfiguredAuthorizedAndVisible = orderedVisible.Any(e =>
                e.AccessState == MenuAccessState.Authorized
                && !e.IsHiddenInSidebar
                && !string.IsNullOrWhiteSpace(e.NormalizedRoute)
                && string.Equals(
                    e.NormalizedRoute,
                    normalizedConfigured,
                    StringComparison.OrdinalIgnoreCase
                )
            );
            if (isConfiguredAuthorizedAndVisible)
            {
                return normalizedConfigured;
            }
        }

        return orderedVisible
            .Where(e =>
                e.AccessState == MenuAccessState.Authorized
                && !e.IsHiddenInSidebar
                && !string.IsNullOrWhiteSpace(e.NormalizedRoute)
                && !e.NormalizedRoute.Contains('[')
                && !e.NormalizedRoute.Contains(']')
                && !e.NormalizedRoute.Contains('{')
                && !e.NormalizedRoute.Contains('}')
                && LandingTargetValidator.IsValidInternalLeafHref(e.Item.Href)
            )
            .Select(e => e.NormalizedRoute)
            .FirstOrDefault();
    }

    private static bool TryResolveDeepLink(
        string? redirectPath,
        MenuAccessEvaluationResult evaluation,
        out string safeRedirect,
        out string? workspaceKey
    )
    {
        safeRedirect = "/";
        workspaceKey = null;

        if (string.IsNullOrWhiteSpace(redirectPath) || redirectPath.Any(char.IsControl))
            return false;

        var trimmed = redirectPath.Trim();
        if (
            !trimmed.StartsWith('/')
            || trimmed.StartsWith("//", StringComparison.Ordinal)
            || trimmed.StartsWith("/\\", StringComparison.Ordinal)
            || trimmed.Contains("://", StringComparison.Ordinal)
        )
        {
            return false;
        }

        var queryIdx = trimmed.IndexOf('?');
        var fragmentIdx = trimmed.IndexOf('#');
        var splitIdx = (queryIdx, fragmentIdx) switch
        {
            (< 0, < 0) => -1,
            (< 0, >= 0) => fragmentIdx,
            (>= 0, < 0) => queryIdx,
            _ => Math.Min(queryIdx, fragmentIdx),
        };

        var pathPart = splitIdx >= 0 ? trimmed[..splitIdx] : trimmed;
        var suffixPart = splitIdx >= 0 ? trimmed[splitIdx..] : string.Empty;
        var normalizedPath = MenuAccessEvaluator.NormalizeRoute(pathPart);

        if (
            string.IsNullOrWhiteSpace(normalizedPath)
            || DisallowedDeepLinkRoutes.Contains(normalizedPath)
            || normalizedPath.StartsWith("/login/", StringComparison.OrdinalIgnoreCase)
            || normalizedPath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        if (string.Equals(normalizedPath, "/hub", StringComparison.OrdinalIgnoreCase))
        {
            safeRedirect = normalizedPath + suffixPart;
            return true;
        }

        var descriptor = evaluation.RouteDescriptors.FirstOrDefault(d =>
            string.Equals(d.Route, normalizedPath, StringComparison.OrdinalIgnoreCase)
        );
        if (descriptor is not null)
        {
            if (descriptor.AccessState != MenuAccessState.Authorized)
                return false;

            workspaceKey = descriptor.WorkspaceKey;
            safeRedirect = normalizedPath + suffixPart;
            return true;
        }

        var isAuthorized = evaluation.AuthorizedRoutes.Any(r =>
            string.Equals(r, normalizedPath, StringComparison.OrdinalIgnoreCase)
        );
        if (!isAuthorized)
            return false;

        workspaceKey = evaluation
            .WorkspaceRouteMap.FirstOrDefault(kvp =>
                kvp.Value.Any(r =>
                    string.Equals(r, normalizedPath, StringComparison.OrdinalIgnoreCase)
                )
            )
            .Key;
        safeRedirect = normalizedPath + suffixPart;
        return true;
    }

    private LandingResolutionDto ResolveCardinalityFallback(
        MenuAccessEvaluationResult evaluation,
        bool isTenantContext,
        bool wasFallbackApplied,
        string? fallbackReason,
        bool isSuperAdminImmune = false,
        Guid? adminId = null,
        Guid? effectiveTenantId = null,
        bool isImpersonating = false
    )
    {
        var unlockedOperational = evaluation
            .Workspaces.Where(w =>
                w.IsIncludedInRail && !w.IsLocked && w.AccessibleVisibleItemCount > 0
            )
            .ToList();

        if (unlockedOperational.Count == 1)
        {
            var single = unlockedOperational[0];
            var entry = ResolveWorkspaceEntry(
                single,
                evaluation,
                isTenantContext,
                isSuperAdminImmune,
                includeCandidateTrace: false,
                adminId: adminId,
                effectiveTenantId: effectiveTenantId,
                isImpersonating: isImpersonating,
                recordTelemetry: true
            );
            var homeRoute = entry.EffectiveHomeRoute ?? "/hub";
            var targetKind =
                string.Equals(homeRoute, "/overview", StringComparison.OrdinalIgnoreCase)
                    ? "overview"
                : string.Equals(homeRoute, "/hub", StringComparison.OrdinalIgnoreCase) ? "hub"
                : "workspace";
            return new LandingResolutionDto(
                targetKind,
                homeRoute,
                string.Equals(targetKind, "hub", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : single.Workspace.Key,
                "SingleWorkspaceAutoLaunch",
                false,
                null,
                wasFallbackApplied || entry.WasFallbackApplied,
                fallbackReason ?? entry.FallbackReason
            );
        }

        var sourceReason =
            unlockedOperational.Count == 0 ? "ZeroWorkspaceHub" : "MultiWorkspaceHub";
        return new LandingResolutionDto(
            "hub",
            "/hub",
            null,
            sourceReason,
            false,
            null,
            wasFallbackApplied,
            fallbackReason
        );
    }
}
