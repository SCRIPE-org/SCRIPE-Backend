using System.Diagnostics;
using System.Diagnostics.Metrics;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Deterministic 6-tier post-login and context-switch landing resolver with Super Admin immunity,
/// live authorization/entitlement verification, OpenTelemetry diagnostics, and structured fallback logging.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    internal const string TelemetrySourceName = "SCRIPE.Identity.Navigation";

    private static readonly ActivitySource ActivitySource = new(TelemetrySourceName, "1.0.0");
    private static readonly Meter NavigationMeter = new(TelemetrySourceName, "1.0.0");

    private static readonly Counter<long> ResolutionsCounter = NavigationMeter.CreateCounter<long>(
        "scripe.auth.landing.resolutions.total",
        "resolutions",
        "Total post-login and context-switch landing target resolutions."
    );

    private static readonly Counter<long> FallbacksCounter = NavigationMeter.CreateCounter<long>(
        "scripe.auth.landing.fallbacks.total",
        "fallbacks",
        "Total landing target fallbacks triggered by stale, locked, or unauthorized destinations."
    );

    private static readonly Counter<long> DeepLinksRejectedCounter =
        NavigationMeter.CreateCounter<long>(
            "scripe.nav.landing.deeplink_rejected",
            "rejections",
            "Total deep-link redirects rejected during Tier 1 landing resolution."
        );

    private static readonly Counter<long> WorkspaceEntryResolutionsCounter =
        NavigationMeter.CreateCounter<long>(
            "scripe.nav.workspace_entry.resolutions.total",
            "resolutions",
            "Total per-workspace entry start-page resolutions across the 6-tier hierarchy."
        );

    private static readonly Counter<long> WorkspaceEntryFallbacksCounter =
        NavigationMeter.CreateCounter<long>(
            "scripe.nav.workspace_entry.fallbacks.total",
            "fallbacks",
            "Total per-workspace entry start-page fallbacks triggered by stale, locked, hidden, or unauthorized destinations."
        );

    private readonly ILogger<AdminLandingResolutionService> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminLandingResolutionService"/>.
    /// </summary>
    public AdminLandingResolutionService(ILogger<AdminLandingResolutionService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Resolves the canonical landing destination across Tiers 0-5 for the current authenticated user context.
    /// </summary>
    public Task<LandingResolutionDto> ResolveAsync(
        MenuAccessEvaluationResult evaluation,
        AdminPreference? preference,
        ICurrentUser currentUser,
        Guid? effectiveTenantId,
        bool includeCandidateTrace = false,
        string? redirectPath = null,
        bool mustChangePassword = false,
        string? subscriptionStatus = null
    )
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        ArgumentNullException.ThrowIfNull(currentUser);

        var outcome = ResolveWithTrace(
            evaluation: evaluation,
            preference: preference,
            effectiveTenantId: effectiveTenantId,
            claimTenantId: currentUser.ClaimTenantId,
            isSuperAdmin: currentUser.IsSuperAdmin,
            isSystemProtectedAdmin: currentUser.IsSystemProtectedAdmin,
            isMembershipContext: currentUser.IsMembershipContext,
            includeCandidateTrace: includeCandidateTrace,
            redirectPath: redirectPath,
            mustChangePassword: mustChangePassword
                || evaluation.LoadedAdmin?.MustChangePassword == true,
            subscriptionStatus: subscriptionStatus,
            adminId: currentUser.Id,
            isImpersonating: currentUser.IsImpersonating
        );

        return Task.FromResult(outcome.Landing);
    }

    /// <summary>
    /// Resolves the landing destination together with SRE candidate trace metadata for explicit principal state.
    /// </summary>
    public AdminLandingResolutionOutcome ResolveWithTrace(
        MenuAccessEvaluationResult evaluation,
        AdminPreference? preference,
        Guid? effectiveTenantId,
        Guid? claimTenantId,
        bool isSuperAdmin,
        bool isSystemProtectedAdmin,
        bool isMembershipContext,
        bool includeCandidateTrace = false,
        string? redirectPath = null,
        bool mustChangePassword = false,
        string? subscriptionStatus = null,
        Guid? adminId = null,
        bool isImpersonating = false
    )
    {
        ArgumentNullException.ThrowIfNull(evaluation);

        using var activity = ActivitySource.StartActivity("Identity.ResolveLandingTarget");
        var contextType = effectiveTenantId.HasValue ? "tenant" : "platform";
        var contextKey = effectiveTenantId?.ToString("D") ?? "platform";
        var scopedRoles = evaluation.ScopedRoles ?? [];

        var isPlatformSuperAdmin =
            !isMembershipContext
            && (isSystemProtectedAdmin || (isSuperAdmin && !claimTenantId.HasValue));
        // Preserve Tenant Super Admin immunity across verified child-tenant drill-downs
        // (when !isMembershipContext, TenantContextMiddleware / ResolveTargetContext already
        // ensured effectiveTenantId is the home tenant or a verified descendant).
        var isTenantSuperAdminInContext =
            !isPlatformSuperAdmin
            && !isMembershipContext
            && effectiveTenantId.HasValue
            && (
                (claimTenantId.HasValue && isSuperAdmin)
                || scopedRoles.Any(r => r.IsTenantSuperAdmin)
            );

        var activePreferenceTarget = StartupPreferencesHelper.GetActiveStartupTarget(
            preference?.StartupPreferencesJson,
            contextKey
        );

        var traces = includeCandidateTrace ? new List<LandingResolutionCandidateTraceDto>() : null;

        var resolved = ResolveCascade(
            evaluation,
            scopedRoles,
            effectiveTenantId,
            isPlatformSuperAdmin,
            isTenantSuperAdminInContext,
            activePreferenceTarget,
            redirectPath,
            mustChangePassword,
            subscriptionStatus,
            traces,
            adminId ?? evaluation.LoadedAdmin?.Id,
            isImpersonating
        );

        RecordTelemetry(activity, resolved, contextType);
        return new AdminLandingResolutionOutcome(
            resolved,
            activePreferenceTarget,
            isPlatformSuperAdmin,
            isTenantSuperAdminInContext,
            traces is null ? [] : traces
        );
    }

    private void RecordTelemetry(
        Activity? activity,
        LandingResolutionDto resolved,
        string contextType
    )
    {
        activity?.SetTag("landing.source_reason", resolved.SourceReason);
        activity?.SetTag("landing.target_kind", resolved.TargetKind);
        activity?.SetTag("landing.context_type", contextType);
        activity?.SetTag("landing.fallback_applied", resolved.WasFallbackApplied);

        ResolutionsCounter.Add(
            1,
            new KeyValuePair<string, object?>("source_reason", resolved.SourceReason),
            new KeyValuePair<string, object?>("target_kind", resolved.TargetKind),
            new KeyValuePair<string, object?>("context_type", contextType)
        );

        if (resolved.WasFallbackApplied)
        {
            var reason = resolved.FallbackReason ?? "target_unavailable";
            FallbacksCounter.Add(1, new KeyValuePair<string, object?>("fallback_reason", reason));
            _logger.LogWarning(
                "Landing resolution fallback applied ({FallbackReason}) -> routed to {Route} via {SourceReason} ({ContextType}).",
                reason,
                resolved.Route,
                resolved.SourceReason,
                contextType
            );
        }
    }

    /// <summary>
    /// Evaluates Tier 1 explicit <c>?redirect=</c> deep links post-cache against the cached
    /// route authorization surface without polluting shared navigation cache entries.
    /// </summary>
    internal static LandingResolutionDto? ApplyPostCacheDeepLink(
        string? redirectPath,
        IReadOnlyList<AuthorizedRouteDescriptor>? routeDescriptors,
        IReadOnlyList<string>? authorizedRoutes,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? workspaceRouteMap,
        LandingResolutionDto? baseLanding,
        bool isTenantContext
    )
    {
        if (string.IsNullOrWhiteSpace(redirectPath))
            return baseLanding;

        // Tier 0 gates (MustChangePassword / PendingPayment) strictly beat Tier 1 deep links.
        if (string.Equals(baseLanding?.TargetKind, "gate", StringComparison.OrdinalIgnoreCase))
            return baseLanding;

        var evalView = new MenuAccessEvaluationResult(
            Workspaces: [],
            WorkspaceById: new Dictionary<Guid, EvaluatedWorkspace>(),
            AllEvaluatedItems: [],
            AuthorizedRoutes: authorizedRoutes ?? [],
            WorkspaceRouteMap: workspaceRouteMap
                ?? new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase),
            RouteDescriptors: routeDescriptors ?? [],
            UnlockedFeatureFlags: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>()
        );

        if (TryResolveDeepLink(redirectPath, evalView, out var deepRoute, out var deepWorkspace))
        {
            return new LandingResolutionDto(
                "deep_link",
                deepRoute,
                deepWorkspace,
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
        return baseLanding;
    }
}
