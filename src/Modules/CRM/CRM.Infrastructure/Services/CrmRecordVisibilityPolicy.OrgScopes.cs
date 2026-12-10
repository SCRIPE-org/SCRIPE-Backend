using Core.Application.Authorization;

namespace CRM.Infrastructure.Services;

/// <summary>
/// OrganizationCore team, HRMS reporting hierarchy, and HRMS branch/department colleague
/// scope expansion helpers for <see cref="CrmRecordVisibilityPolicy"/>.
/// </summary>
public sealed partial class CrmRecordVisibilityPolicy
{
    private async Task ExpandOrgAndHierarchyScopesAsync(
        Guid tenantId,
        Guid callerUserId,
        IReadOnlySet<RecordScopeKind> resolvedScopes,
        bool isWriteAction,
        HashSet<Guid> callerTeamIds,
        HashSet<Guid> teamIds,
        HashSet<Guid> ownerIds,
        CancellationToken ct
    )
    {
        var needsTeamMembership =
            resolvedScopes.Contains(RecordScopeKind.Team)
            || resolvedScopes.Contains(RecordScopeKind.ManagedTeams)
            || resolvedScopes.Contains(RecordScopeKind.PipelineAll)
            || resolvedScopes.Contains(RecordScopeKind.TenantAll);

        if (needsTeamMembership && _teamMembershipReader is not null)
        {
            foreach (
                var tid in await _teamMembershipReader.GetMemberTeamIdsAsync(
                    tenantId,
                    callerUserId,
                    ct
                )
            )
            {
                callerTeamIds.Add(tid);
            }
        }

        if (resolvedScopes.Contains(RecordScopeKind.Team))
        {
            foreach (var tid in callerTeamIds)
            {
                teamIds.Add(tid);
            }
        }

        if (resolvedScopes.Contains(RecordScopeKind.ManagedTeams))
        {
            if (_teamMembershipReader is not null)
            {
                foreach (
                    var tid in await _teamMembershipReader.GetLedTeamIdsAsync(
                        tenantId,
                        callerUserId,
                        ct
                    )
                )
                {
                    teamIds.Add(tid);
                }
            }

            if (!isWriteAction && _staffReader is not null)
            {
                foreach (
                    var uid in await _staffReader.GetSubordinateUserIdsAsync(
                        tenantId,
                        callerUserId,
                        maxDepth: 1,
                        ct: ct
                    )
                )
                {
                    ownerIds.Add(uid);
                }
            }
        }

        if (resolvedScopes.Contains(RecordScopeKind.DirectReports) && _staffReader is not null)
        {
            foreach (
                var uid in await _staffReader.GetSubordinateUserIdsAsync(
                    tenantId,
                    callerUserId,
                    maxDepth: 1,
                    ct: ct
                )
            )
            {
                ownerIds.Add(uid);
            }
        }

        // Security invariant: multi-level indirect reporting tree grants read oversight only,
        // never implicit mutation authority across 10 hierarchy levels.
        if (
            !isWriteAction
            && resolvedScopes.Contains(RecordScopeKind.ReportingTree)
            && _staffReader is not null
        )
        {
            foreach (
                var uid in await _staffReader.GetSubordinateUserIdsAsync(
                    tenantId,
                    callerUserId,
                    maxDepth: 10,
                    ct: ct
                )
            )
            {
                ownerIds.Add(uid);
            }
        }

        if (
            (
                resolvedScopes.Contains(RecordScopeKind.Branch)
                || resolvedScopes.Contains(RecordScopeKind.OperationalUnit)
            ) && _staffReader is not null
        )
        {
            foreach (
                var uid in await _staffReader.GetColleagueUserIdsInSameBranchesAsync(
                    tenantId,
                    callerUserId,
                    ct
                )
            )
            {
                ownerIds.Add(uid);
            }
        }

        if (resolvedScopes.Contains(RecordScopeKind.Department) && _staffReader is not null)
        {
            foreach (
                var uid in await _staffReader.GetColleagueUserIdsInSameDepartmentsAsync(
                    tenantId,
                    callerUserId,
                    ct
                )
            )
            {
                ownerIds.Add(uid);
            }
        }
    }
}
