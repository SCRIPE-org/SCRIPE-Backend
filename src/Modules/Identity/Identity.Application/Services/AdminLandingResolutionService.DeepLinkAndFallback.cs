using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;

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
    /// Computes context-aware effective home route for a workspace group.
    /// </summary>
    internal static string? ComputeEffectiveHomeRoute(
        EvaluatedWorkspace wsEval,
        bool hasTenantContext
    )
    {
        var configured = hasTenantContext
            ? wsEval.Workspace.HomeRoute
            : (wsEval.EffectivePlatformHomeRoute ?? wsEval.Workspace.HomeRoute);

        var normalizedConfigured = MenuAccessEvaluator.NormalizeRoute(configured);
        if (!string.IsNullOrWhiteSpace(normalizedConfigured))
            return normalizedConfigured;

        return wsEval
            .SidebarVisibleItems.Select(e => e.NormalizedRoute)
            .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r));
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

    private static LandingResolutionDto ResolveCardinalityFallback(
        MenuAccessEvaluationResult evaluation,
        bool isTenantContext,
        bool wasFallbackApplied,
        string? fallbackReason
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
            var homeRoute = ComputeEffectiveHomeRoute(single, isTenantContext) ?? "/hub";
            var targetKind = string.Equals(homeRoute, "/overview", StringComparison.OrdinalIgnoreCase)
                ? "overview"
                : string.Equals(homeRoute, "/hub", StringComparison.OrdinalIgnoreCase)
                    ? "hub"
                    : "workspace";
            return new LandingResolutionDto(
                targetKind,
                homeRoute,
                single.Workspace.Key,
                "SingleWorkspaceAutoLaunch",
                false,
                null,
                wasFallbackApplied,
                fallbackReason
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
