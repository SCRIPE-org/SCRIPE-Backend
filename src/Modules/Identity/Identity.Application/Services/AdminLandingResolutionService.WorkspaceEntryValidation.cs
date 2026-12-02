using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial helper methods for <see cref="AdminLandingResolutionService"/> performing live
/// workspace entry item validation, override localization, and diagnostic trace projection.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    private static bool TryValidateLiveWorkspaceEntryItem(
        EvaluatedWorkspace wsEval,
        Guid menuItemId,
        MenuItem? entityHint,
        IReadOnlyDictionary<Guid, EvaluatedMenuItem> itemByIdAll,
        out EvaluatedMenuItem validLeaf,
        out string failureReason,
        out string? attemptedSlug
    )
    {
        attemptedSlug = entityHint?.Slug;
        if (!itemByIdAll.TryGetValue(menuItemId, out var evaluated))
        {
            validLeaf = default!;
            failureReason = "target_unavailable";
            return false;
        }

        attemptedSlug = evaluated.Item.Slug;
        if (
            evaluated.Item.WorkspaceId != wsEval.Workspace.Id
            || evaluated.Item.IsDeleted
            || !evaluated.Item.IsActive
            || evaluated.IsHiddenInSidebar
            || string.IsNullOrWhiteSpace(evaluated.NormalizedRoute)
            || !LandingTargetValidator.IsValidStaticLeafHref(evaluated.Item.Href)
        )
        {
            validLeaf = default!;
            failureReason = "target_unavailable";
            return false;
        }

        if (evaluated.AccessState != MenuAccessState.Authorized)
        {
            validLeaf = default!;
            failureReason = MapDescriptorFailureReason(evaluated.AccessState);
            return false;
        }

        validLeaf = evaluated;
        failureReason = string.Empty;
        return true;
    }

    private static bool IsEligibleEntryLeaf(EvaluatedMenuItem e, Guid workspaceId) =>
        e.AccessState == MenuAccessState.Authorized
        && !e.IsHiddenInSidebar
        && !e.Item.IsDeleted
        && e.Item.IsActive
        && e.Item.WorkspaceId == workspaceId
        && !string.IsNullOrWhiteSpace(e.NormalizedRoute)
        && !e.NormalizedRoute.Contains('[')
        && !e.NormalizedRoute.Contains(']')
        && !e.NormalizedRoute.Contains('{')
        && !e.NormalizedRoute.Contains('}')
        && LandingTargetValidator.IsValidStaticLeafHref(e.Item.Href);

    private static (string NameEn, string NameAr) ResolveEffectiveLeafLabels(
        MenuItem item,
        IReadOnlyDictionary<Guid, TenantMenuOverride>? overrides
    )
    {
        if (overrides is not null && overrides.TryGetValue(item.Id, out var ov))
        {
            var en = !string.IsNullOrWhiteSpace(ov.NameEnOverride)
                ? ov.NameEnOverride!
                : item.NameEn;
            var ar = !string.IsNullOrWhiteSpace(ov.NameArOverride)
                ? ov.NameArOverride!
                : item.NameAr;
            return (en, ar);
        }

        return (item.NameEn, item.NameAr);
    }

    private static string? ResolveTraceSlug(
        Guid menuItemId,
        MenuItem? entityHint,
        IReadOnlyDictionary<Guid, EvaluatedMenuItem> itemByIdAll
    ) =>
        itemByIdAll.TryGetValue(menuItemId, out var evaluated)
            ? evaluated.Item.Slug
            : entityHint?.Slug;

    private static string? ResolveTraceRoute(
        Guid menuItemId,
        MenuItem? entityHint,
        IReadOnlyDictionary<Guid, EvaluatedMenuItem> itemByIdAll
    ) =>
        itemByIdAll.TryGetValue(menuItemId, out var evaluated)
            ? evaluated.NormalizedRoute
            : MenuAccessEvaluator.NormalizeRoute(entityHint?.Href);

    private static string FormatMenuTargetToken(string slug) => $"menu:{slug}";

    private static int CompareWorkspaceRolePrecedence(Role a, Role b)
    {
        var tenantCmp = (a.TenantId.HasValue ? 0 : 1).CompareTo(b.TenantId.HasValue ? 0 : 1);
        if (tenantCmp != 0)
            return tenantCmp;

        var priorityCmp = a.Priority.CompareTo(b.Priority);
        if (priorityCmp != 0)
            return priorityCmp;

        var codeCmp = StringComparer.Ordinal.Compare(a.Code, b.Code);
        return codeCmp != 0 ? codeCmp : a.Id.CompareTo(b.Id);
    }

    private static WorkspaceEntryCandidateTraceDto BuildWorkspaceEntryTrace(
        Role role,
        string? menuSlug,
        string? route,
        bool isEnforced,
        string outcome,
        string? outcomeReason
    ) =>
        new(
            RoleCode: role.Code,
            RoleName: role.NameEn,
            Priority: role.Priority,
            IsTenantScoped: role.TenantId.HasValue,
            IsTenantSuperAdmin: role.IsTenantSuperAdmin,
            MenuSlug: menuSlug,
            Route: route,
            IsEnforced: isEnforced,
            Outcome: outcome,
            OutcomeReason: outcomeReason
        );
}
