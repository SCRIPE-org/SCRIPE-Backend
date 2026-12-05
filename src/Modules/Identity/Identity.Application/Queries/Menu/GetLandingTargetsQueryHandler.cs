using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handles <see cref="GetLandingTargetsQuery"/> by projecting authorized, unlocked workspaces and flat
/// sidebar-visible leaf menu targets in canonical tree sort order with localized breadcrumbs.
/// </summary>
public sealed partial class GetLandingTargetsQueryHandler
    : IRequestHandler<GetLandingTargetsQuery, Result<LandingTargetsCatalogResponse>>
{
    internal const string ScopeCurrentContext = "current_context";
    internal const string ScopePlatformRole = "platform_role";
    internal const string ScopeTenantRole = "tenant_role";

    private readonly IMenuAccessEvaluationService _evaluationService;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetLandingTargetsQueryHandler"/>.
    /// </summary>
    public GetLandingTargetsQueryHandler(
        IMenuAccessEvaluationService evaluationService,
        ICurrentUser currentUser
    )
    {
        _evaluationService = evaluationService;
        _currentUser = currentUser;
    }

    /// <inheritdoc />
    public async Task<Result<LandingTargetsCatalogResponse>> Handle(
        GetLandingTargetsQuery request,
        CancellationToken ct
    )
    {
        var scopeMode = GetLandingTargetsQuery.NormalizeScopeMode(request.ScopeMode);
        if (
            scopeMode != ScopeCurrentContext
            && scopeMode != ScopePlatformRole
            && scopeMode != ScopeTenantRole
        )
        {
            return Result.Failure<LandingTargetsCatalogResponse>(
                Error.Validation(
                    ErrorCodes.InvalidLandingTarget,
                    $"Invalid scopeMode '{request.ScopeMode}'. Expected 'current_context', 'platform_role', or 'tenant_role'."
                )
            );
        }

        var effectiveTenantId = _currentUser.ContextTenantId
            ?? _currentUser.ClaimTenantId
            ?? _currentUser.TenantId;
        var hasTenantContext = effectiveTenantId.HasValue;
        var contextKey = effectiveTenantId?.ToString("D") ?? "platform";

        // Tenant-bound callers must never inspect platform-scoped role landing targets or
        // trigger a platform-level evaluation across admin/platform workspaces.
        if (
            scopeMode == ScopePlatformRole
            && _currentUser.ClaimTenantId.HasValue
            && !_currentUser.IsSystemProtectedAdmin
        )
        {
            return Result<LandingTargetsCatalogResponse>.Success(
                new LandingTargetsCatalogResponse(scopeMode, contextKey, false, [], [])
            );
        }

        var evaluation = await _evaluationService.EvaluateForCurrentUserAsync(ct);
        var workspaces = new List<LandingTargetWorkspaceDto>();
        var items = new List<LandingTargetMenuItemDto>();

        var unlockedWorkspaceById = new Dictionary<Guid, EvaluatedWorkspace>();
        foreach (var wsEval in evaluation.Workspaces)
        {
            if (IsWorkspaceEligible(wsEval, scopeMode))
            {
                unlockedWorkspaceById[wsEval.Workspace.Id] = wsEval;
            }
        }

        var overviewAuthorized = IsOverviewAuthorized(evaluation, unlockedWorkspaceById, scopeMode);

        foreach (var wsEval in evaluation.Workspaces)
        {
            if (!unlockedWorkspaceById.ContainsKey(wsEval.Workspace.Id))
            {
                continue;
            }

            var ws = wsEval.Workspace;
            var orderedVisible = MenuAccessEvaluator.OrderItemsInCanonicalTreeOrder(
                wsEval.SidebarVisibleItems,
                evaluation.OverridesByMenuItemId,
                wsEval.AllEvaluatedItems
            );

            var scopedVisibleLeaves = new List<EvaluatedMenuItem>();
            foreach (var candidate in orderedVisible)
            {
                if (!MatchesScopeFilter(candidate, scopeMode))
                {
                    continue;
                }

                if (
                    string.IsNullOrWhiteSpace(candidate.NormalizedRoute)
                    || candidate.NormalizedRoute.Contains('[')
                    || candidate.NormalizedRoute.Contains(']')
                    || candidate.NormalizedRoute.Contains('{')
                    || candidate.NormalizedRoute.Contains('}')
                    || !LandingTargetValidator.IsValidInternalLeafHref(candidate.NormalizedRoute)
                )
                {
                    continue;
                }

                scopedVisibleLeaves.Add(candidate);
            }

            var effectiveHomeRoute = ResolveScopedEffectiveHomeRoute(
                wsEval,
                hasTenantContext,
                scopedVisibleLeaves,
                evaluation.OverridesByMenuItemId
            );

            if (scopedVisibleLeaves.Count == 0 && string.IsNullOrEmpty(effectiveHomeRoute))
            {
                continue;
            }

            var contextScope = ws.ContextScope.ToString();
            workspaces.Add(
                new LandingTargetWorkspaceDto(
                    WorkspaceKey: ws.Key,
                    WorkspaceNameEn: ws.NameEn,
                    WorkspaceNameAr: ws.NameAr,
                    WorkspaceIcon: ws.Icon,
                    WorkspaceSortOrder: ws.SortOrder,
                    WorkspaceType: ws.Type.ToString(),
                    ContextScope: contextScope,
                    EffectiveHomeRoute: effectiveHomeRoute
                )
            );

            var itemLookup = BuildItemLookup(wsEval.AllEvaluatedItems);
            foreach (var leaf in scopedVisibleLeaves)
            {
                var route = leaf.NormalizedRoute!;

                var (nameEn, nameAr) = ResolveEffectiveNames(
                    leaf.Item,
                    evaluation.OverridesByMenuItemId
                );
                var (breadcrumbEn, breadcrumbAr) = BuildBreadcrumbs(
                    leaf.Item,
                    itemLookup,
                    evaluation.OverridesByMenuItemId
                );

                items.Add(
                    new LandingTargetMenuItemDto(
                        WorkspaceKey: ws.Key,
                        WorkspaceNameEn: ws.NameEn,
                        WorkspaceNameAr: ws.NameAr,
                        ContextScope: contextScope,
                        Slug: leaf.Item.Slug,
                        NameEn: nameEn,
                        NameAr: nameAr,
                        Route: route,
                        BreadcrumbEn: breadcrumbEn,
                        BreadcrumbAr: breadcrumbAr
                    )
                );
            }
        }

        return Result<LandingTargetsCatalogResponse>.Success(
            new LandingTargetsCatalogResponse(
                ScopeMode: scopeMode,
                ContextKey: contextKey,
                OverviewAuthorized: overviewAuthorized,
                Workspaces: workspaces,
                Items: items
            )
        );
    }
}
