using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Partial implementation of <see cref="AdminLandingResolutionService"/> implementing deterministic 4-key role ranking and candidate trace output.
/// </summary>
public sealed partial class AdminLandingResolutionService
{
    private sealed record RankedRoleCandidate(
        Role Role,
        int TenantSpecificityRank,
        int SpecificityRank,
        string TargetKind,
        string Route,
        string? WorkspaceKey,
        bool WasEntryFallbackApplied = false,
        string? EntryFallbackReason = null
    );

    private static (
        RankedRoleCandidate? Winner,
        bool HadInvalidCandidate,
        string? FirstFailureReason
    ) SelectBestRoleCandidate(
        IReadOnlyList<Role> scopedRoles,
        MenuAccessEvaluationResult evaluation,
        bool isTenantContext,
        bool enforcedOnly,
        bool isSuperAdminImmune,
        List<LandingResolutionCandidateTraceDto>? traces,
        Guid? effectiveTenantId = null,
        Guid? adminId = null,
        bool isImpersonating = false,
        AdminLandingResolutionService? telemetryService = null
    )
    {
        if (scopedRoles.Count == 0)
            return (null, false, null);

        var validCandidates = new List<RankedRoleCandidate>();
        var skippedReasons = new List<(Role Role, string Reason)>();

        foreach (var role in scopedRoles)
        {
            if (enforcedOnly && !role.IsLandingEnforced)
                continue;

            if (!enforcedOnly && role.IsLandingEnforced)
                continue;

            if (isSuperAdminImmune)
            {
                traces?.Add(BuildTrace(role, "SkippedImmune", "SuperAdminImmune"));
                continue;
            }

            if (
                string.IsNullOrWhiteSpace(role.DefaultLandingTarget)
                || string.Equals(
                    role.DefaultLandingTarget.Trim(),
                    "default",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                traces?.Add(BuildTrace(role, "Deferred", "DefaultTarget"));
                continue;
            }

            if (
                !TryResolveTarget(
                    role.DefaultLandingTarget,
                    evaluation,
                    isTenantContext,
                    allowHubAndDefault: !enforcedOnly,
                    out var targetResolved,
                    out var failureReason,
                    isSuperAdminImmune,
                    effectiveTenantId,
                    adminId,
                    isImpersonating,
                    telemetryService
                )
            )
            {
                var reason = failureReason ?? "target_unavailable";
                skippedReasons.Add((role, reason));
                traces?.Add(BuildTrace(role, "SkippedInvalid", reason));
                continue;
            }

            validCandidates.Add(
                new RankedRoleCandidate(
                    role,
                    role.TenantId.HasValue ? 0 : 1,
                    GetSpecificityRank(role.DefaultLandingTarget),
                    targetResolved.TargetKind,
                    targetResolved.Route,
                    targetResolved.WorkspaceKey,
                    targetResolved.WasFallbackApplied,
                    targetResolved.FallbackReason
                )
            );
        }

        if (validCandidates.Count == 0)
        {
            var firstReason = skippedReasons
                .OrderBy(s => s.Role.TenantId.HasValue ? 0 : 1)
                .ThenBy(s => s.Role.Priority)
                .ThenBy(s => s.Role.Code, StringComparer.Ordinal)
                .FirstOrDefault()
                .Reason;
            return (null, skippedReasons.Count > 0, firstReason);
        }

        var ordered = validCandidates
            .OrderBy(c => c.TenantSpecificityRank)
            .ThenBy(c => c.Role.Priority)
            .ThenBy(c => c.SpecificityRank)
            .ThenBy(c => c.Role.Code, StringComparer.Ordinal)
            .ThenBy(c => c.Role.Id)
            .ToList();

        var winner = ordered[0];
        traces?.Add(
            BuildTrace(winner.Role, "Selected", enforcedOnly ? "RoleEnforced" : "RoleDefault")
        );

        for (var i = 1; i < ordered.Count; i++)
        {
            traces?.Add(
                BuildTrace(ordered[i].Role, "Superseded", $"SupersededBy:{winner.Role.Code}")
            );
        }

        var higherInvalid = skippedReasons.FirstOrDefault(s =>
            CompareRolePrecedence(s.Role, winner.Role) < 0
        );
        return (winner, higherInvalid.Role is not null, higherInvalid.Reason);
    }

    private static int CompareRolePrecedence(Role a, Role b)
    {
        var tenantCmp = (a.TenantId.HasValue ? 0 : 1).CompareTo(b.TenantId.HasValue ? 0 : 1);
        if (tenantCmp != 0)
            return tenantCmp;

        var priorityCmp = a.Priority.CompareTo(b.Priority);
        if (priorityCmp != 0)
            return priorityCmp;

        var specCmp = GetSpecificityRank(a.DefaultLandingTarget)
            .CompareTo(GetSpecificityRank(b.DefaultLandingTarget));
        if (specCmp != 0)
            return specCmp;

        var codeCmp = StringComparer.Ordinal.Compare(a.Code, b.Code);
        return codeCmp != 0 ? codeCmp : a.Id.CompareTo(b.Id);
    }

    private static int GetSpecificityRank(string? target)
    {
        if (!LandingTargetParser.TryParse(target, out var parsed))
            return 4;

        return parsed.Kind switch
        {
            LandingTargetKind.MenuItem => 0,
            LandingTargetKind.Workspace => 1,
            LandingTargetKind.Overview => 2,
            LandingTargetKind.Hub => 3,
            _ => 4,
        };
    }

    private static LandingResolutionCandidateTraceDto BuildTrace(
        Role role,
        string outcome,
        string? reason
    ) =>
        new(
            role.Code,
            role.NameEn,
            role.Priority,
            role.TenantId.HasValue,
            role.IsTenantSuperAdmin,
            role.DefaultLandingTarget,
            role.IsLandingEnforced,
            outcome,
            reason
        );
}
