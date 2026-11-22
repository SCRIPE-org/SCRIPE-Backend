using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Menu;

namespace Identity.Application.Services;

/// <summary>
/// Builds scoped SRE diagnostics explaining per-workspace entry start-page precedence,
/// live fallbacks, and role candidate rankings without exposing out-of-scope role metadata.
/// </summary>
public sealed class WorkspaceEntryDiagnosticsService : IWorkspaceEntryDiagnosticsService
{
    /// <inheritdoc />
    public IReadOnlyList<WorkspaceEntryDiagnosticDto> BuildDiagnostics(
        MenuAccessEvaluationResult evaluation,
        Guid? effectiveTenantId,
        bool isSuperAdminImmune,
        string? workspaceKeyFilter = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null
    )
    {
        ArgumentNullException.ThrowIfNull(evaluation);

        var hasTenantContext = effectiveTenantId.HasValue;
        var normalizedFilter = string.IsNullOrWhiteSpace(workspaceKeyFilter)
            ? null
            : workspaceKeyFilter.Trim();

        HashSet<Guid>? accessibleSet = null;
        HashSet<string>? visibleRoleCodes = null;
        if (accessibleTenantIds is not null)
        {
            accessibleSet = accessibleTenantIds.ToHashSet();
            visibleRoleCodes = (evaluation.ScopedRoles ?? [])
                .Where(r => r.TenantId.HasValue && accessibleSet.Contains(r.TenantId.Value))
                .Select(r => r.Code)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        var diagnostics = new List<WorkspaceEntryDiagnosticDto>();
        foreach (var wsEval in evaluation.Workspaces.OrderBy(w => w.Workspace.SortOrder))
        {
            if (!wsEval.IsIncludedInRail)
                continue;

            if (normalizedFilter is not null)
            {
                if (
                    !string.Equals(
                        wsEval.Workspace.Key,
                        normalizedFilter,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    continue;
                }
            }
            else if (wsEval.IsLocked || wsEval.AccessibleVisibleItemCount <= 0)
            {
                continue;
            }

            if (wsEval.IsLocked)
            {
                diagnostics.Add(
                    new WorkspaceEntryDiagnosticDto(
                        WorkspaceKey: wsEval.Workspace.Key,
                        WorkspaceNameEn: wsEval.Workspace.NameEn,
                        WorkspaceNameAr: wsEval.Workspace.NameAr,
                        ResolvedRoute: null,
                        EffectiveHomeSource: "Locked",
                        EffectiveHomeMenuSlug: null,
                        IsEnforced: false,
                        EnforcingRoleName: null,
                        WasFallbackApplied: true,
                        FallbackReason: wsEval.LockReason ?? "target_locked",
                        RoleCandidates: []
                    )
                );
                continue;
            }

            var resolved = AdminLandingResolutionService.ComputeWorkspaceEntry(
                wsEval,
                evaluation,
                hasTenantContext,
                isSuperAdminImmune,
                includeCandidateTrace: true,
                effectiveTenantId: effectiveTenantId
            );

            var filteredCandidates = resolved.RoleCandidates;
            var enforcingRoleName = resolved.EnforcingRoleName;

            if (visibleRoleCodes is not null)
            {
                filteredCandidates = resolved
                    .RoleCandidates.Where(c =>
                        c.IsTenantScoped && visibleRoleCodes.Contains(c.RoleCode)
                    )
                    .ToList();

                if (
                    resolved.IsEnforced
                    && !string.IsNullOrWhiteSpace(enforcingRoleName)
                    && (
                        string.IsNullOrWhiteSpace(resolved.WinningRoleCode)
                        || !visibleRoleCodes.Contains(resolved.WinningRoleCode)
                    )
                )
                {
                    enforcingRoleName = null;
                }
            }

            diagnostics.Add(
                new WorkspaceEntryDiagnosticDto(
                    WorkspaceKey: wsEval.Workspace.Key,
                    WorkspaceNameEn: wsEval.Workspace.NameEn,
                    WorkspaceNameAr: wsEval.Workspace.NameAr,
                    ResolvedRoute: resolved.EffectiveHomeRoute,
                    EffectiveHomeSource: resolved.EffectiveHomeSource,
                    EffectiveHomeMenuSlug: resolved.EffectiveHomeMenuSlug,
                    IsEnforced: resolved.IsEnforced,
                    EnforcingRoleName: enforcingRoleName,
                    WasFallbackApplied: resolved.WasFallbackApplied,
                    FallbackReason: resolved.FallbackReason,
                    RoleCandidates: filteredCandidates
                )
            );
        }

        return diagnostics;
    }
}
