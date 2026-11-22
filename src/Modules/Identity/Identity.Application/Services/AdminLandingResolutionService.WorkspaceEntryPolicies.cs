using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial helper methods for <see cref="AdminLandingResolutionService"/> ranking
/// <see cref="RoleWorkspaceEntryPolicy"/> candidates via the deterministic 4-key comparator.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    private sealed record RankedWorkspaceEntryCandidate(
        Role Role,
        RoleWorkspaceEntryPolicy Policy,
        EvaluatedMenuItem Leaf,
        int TenantSpecificityRank
    );

    private static (
        RankedWorkspaceEntryCandidate? Winner,
        bool HadInvalidCandidate,
        string? FirstFailureReason,
        string? FirstAttemptedTarget,
        List<WorkspaceEntryCandidateTraceDto>? Traces
    ) EvaluateRoleWorkspacePolicies(
        EvaluatedWorkspace wsEval,
        IReadOnlyList<RoleWorkspaceEntryPolicy> wsPolicies,
        IReadOnlyDictionary<Guid, Role> roleById,
        IReadOnlyDictionary<Guid, EvaluatedMenuItem> itemByIdAll,
        bool enforcedOnly,
        bool isSuperAdminImmune,
        bool includeCandidateTrace
    )
    {
        var traces = includeCandidateTrace ? new List<WorkspaceEntryCandidateTraceDto>() : null;
        var valid = new List<RankedWorkspaceEntryCandidate>();
        var skipped = new List<(Role Role, string Reason, string? Attempted)>();

        foreach (var policy in wsPolicies)
        {
            if (policy.IsEnforced != enforcedOnly)
                continue;

            var role = roleById[policy.RoleId];
            var rawSlug = ResolveTraceSlug(policy.MenuItemId, policy.MenuItem, itemByIdAll);
            var rawRoute = ResolveTraceRoute(policy.MenuItemId, policy.MenuItem, itemByIdAll);

            if (isSuperAdminImmune)
            {
                traces?.Add(
                    BuildWorkspaceEntryTrace(
                        role,
                        rawSlug,
                        rawRoute,
                        policy.IsEnforced,
                        "SkippedImmune",
                        "SuperAdminImmune"
                    )
                );
                continue;
            }

            if (
                !TryValidateLiveWorkspaceEntryItem(
                    wsEval,
                    policy.MenuItemId,
                    policy.MenuItem,
                    itemByIdAll,
                    out var leaf,
                    out var failReason,
                    out var attemptedSlug
                )
            )
            {
                var attempted = attemptedSlug is not null
                    ? FormatMenuTargetToken(attemptedSlug)
                    : policy.MenuItemId.ToString("D");
                skipped.Add((role, failReason, attempted));
                traces?.Add(
                    BuildWorkspaceEntryTrace(
                        role,
                        attemptedSlug ?? rawSlug,
                        rawRoute,
                        policy.IsEnforced,
                        "SkippedInvalid",
                        failReason
                    )
                );
                continue;
            }

            valid.Add(
                new RankedWorkspaceEntryCandidate(
                    role,
                    policy,
                    leaf,
                    role.TenantId.HasValue ? 0 : 1
                )
            );
        }

        if (valid.Count == 0)
        {
            var firstSkipped = skipped
                .OrderBy(s => s.Role.TenantId.HasValue ? 0 : 1)
                .ThenBy(s => s.Role.Priority)
                .ThenBy(s => s.Role.Code, StringComparer.Ordinal)
                .ThenBy(s => s.Role.Id)
                .FirstOrDefault();
            return (null, skipped.Count > 0, firstSkipped.Reason, firstSkipped.Attempted, traces);
        }

        var ordered = valid
            .OrderBy(c => c.TenantSpecificityRank)
            .ThenBy(c => c.Role.Priority)
            .ThenBy(c => c.Role.Code, StringComparer.Ordinal)
            .ThenBy(c => c.Role.Id)
            .ToList();

        var winner = ordered[0];
        traces?.Add(
            BuildWorkspaceEntryTrace(
                winner.Role,
                winner.Leaf.Item.Slug,
                winner.Leaf.NormalizedRoute,
                winner.Policy.IsEnforced,
                "Selected",
                enforcedOnly ? "RoleEnforced" : "RoleDefault"
            )
        );

        for (var i = 1; i < ordered.Count; i++)
        {
            var c = ordered[i];
            traces?.Add(
                BuildWorkspaceEntryTrace(
                    c.Role,
                    c.Leaf.Item.Slug,
                    c.Leaf.NormalizedRoute,
                    c.Policy.IsEnforced,
                    "Superseded",
                    $"SupersededBy:{winner.Role.Code}"
                )
            );
        }

        var higherInvalid = skipped
            .OrderBy(s => s.Role.TenantId.HasValue ? 0 : 1)
            .ThenBy(s => s.Role.Priority)
            .ThenBy(s => s.Role.Code, StringComparer.Ordinal)
            .ThenBy(s => s.Role.Id)
            .FirstOrDefault(s => CompareWorkspaceRolePrecedence(s.Role, winner.Role) < 0);

        return (
            winner,
            higherInvalid.Role is not null,
            higherInvalid.Reason,
            higherInvalid.Attempted,
            traces
        );
    }

    private static IReadOnlyList<WorkspaceEntryCandidateTraceDto> BuildTrailingRoleEntryTraces(
        IReadOnlyList<RoleWorkspaceEntryPolicy> wsPolicies,
        IReadOnlyDictionary<Guid, Role> roleById,
        IReadOnlyDictionary<Guid, EvaluatedMenuItem> itemByIdAll,
        List<WorkspaceEntryCandidateTraceDto> priorTraces,
        string? supersededByRoleCode,
        bool isSuperAdminImmune,
        string? overrideReason = null
    )
    {
        var list = new List<WorkspaceEntryCandidateTraceDto>(priorTraces);
        foreach (var policy in wsPolicies)
        {
            if (policy.IsEnforced)
                continue;

            var role = roleById[policy.RoleId];
            var slug = ResolveTraceSlug(policy.MenuItemId, policy.MenuItem, itemByIdAll);
            var route = ResolveTraceRoute(policy.MenuItemId, policy.MenuItem, itemByIdAll);
            var reason = isSuperAdminImmune
                ? "SuperAdminImmune"
                : overrideReason ?? $"SupersededBy:{supersededByRoleCode}";
            var outcome = isSuperAdminImmune ? "SkippedImmune" : "Superseded";
            list.Add(BuildWorkspaceEntryTrace(role, slug, route, false, outcome, reason));
        }

        return list;
    }

    private static IReadOnlyList<WorkspaceEntryCandidateTraceDto> ConcatTraces(
        List<WorkspaceEntryCandidateTraceDto>? first,
        List<WorkspaceEntryCandidateTraceDto>? second
    )
    {
        if ((first is null || first.Count == 0) && (second is null || second.Count == 0))
            return [];

        var merged = new List<WorkspaceEntryCandidateTraceDto>(
            (first?.Count ?? 0) + (second?.Count ?? 0)
        );
        if (first is not null)
            merged.AddRange(first);
        if (second is not null)
            merged.AddRange(second);
        return merged;
    }
}
