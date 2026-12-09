using Core.Application.Authorization;
using CRM.Application.Authorization;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Option D indivisible Bound Grant evaluation, OrganizationCore team expansion,
/// HRMS reporting hierarchy expansion, and tenant OWD default resolution for <see cref="CrmRecordVisibilityPolicy"/>.
/// </summary>
public sealed partial class CrmRecordVisibilityPolicy
{
    public async Task<CrmActiveGrants> ResolveActiveGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
    {
        var teamIds = new HashSet<Guid>();
        var ownerIds = new HashSet<Guid>();
        var recordIds = new HashSet<Guid>();
        var provenanceParts = new List<string>();

        await LoadManagerGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            targetEntityType,
            teamIds,
            ownerIds,
            recordIds,
            ct
        );

        var (
            hasTenantAll,
            canViewUnassigned,
            hasPipelineAll,
            hasRestrictedOverride,
            effectiveScope,
            callerTeamIds
        ) = await EvaluateCallerBoundGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            targetEntityType,
            teamIds,
            ownerIds,
            recordIds,
            provenanceParts,
            ct
        );

        var (restrictedPipelineIds, accessiblePipelineIds, managedPipelineIds) =
            await LoadPipelineAccessGrantsAsync(
                tenantId,
                callerUserId,
                utcNow,
                callerTeamIds,
                teamIds,
                hasPipelineAll,
                ct
            );

        if (managedPipelineIds.Count > 0 && effectiveScope == RecordScopeNames.Own)
        {
            effectiveScope = RecordScopeNames.PipelineAll;
            provenanceParts.Add("Pipeline Manager ACL");
        }

        var provenanceLabel =
            provenanceParts.Count > 0 ? string.Join(" · ", provenanceParts.Distinct()) : null;

        return new CrmActiveGrants(
            teamIds,
            ownerIds,
            recordIds,
            HasTenantAll: hasTenantAll,
            CanViewUnassigned: canViewUnassigned,
            RestrictedPipelineIds: restrictedPipelineIds,
            AccessiblePipelineIds: accessiblePipelineIds,
            ManagedPipelineIds: managedPipelineIds,
            HasRestrictedPipelineOverride: hasRestrictedOverride,
            EffectiveScope: effectiveScope,
            ProvenanceLabel: provenanceLabel
        );
    }

    private async Task<(
        bool HasTenantAll,
        bool CanViewUnassigned,
        bool HasPipelineAll,
        bool HasRestrictedOverride,
        string EffectiveScope,
        HashSet<Guid> CallerTeamIds
    )> EvaluateCallerBoundGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType,
        HashSet<Guid> teamIds,
        HashSet<Guid> ownerIds,
        HashSet<Guid> recordIds,
        List<string> provenanceParts,
        CancellationToken ct
    )
    {
        var hasTenantAll = false;
        var canViewUnassigned = false;
        var hasPipelineAll = false;
        var hasRestrictedOverride = false;
        var effectiveScope = RecordScopeNames.Own;
        var callerTeamIds = new HashSet<Guid>();

        if (
            _currentUser is null
            || !_currentUser.IsAuthenticated
            || _currentUser.Id != callerUserId
        )
        {
            if (teamIds.Count > 0 || ownerIds.Count > 0)
            {
                effectiveScope = RecordScopeNames.ManagedTeams;
            }

            return (
                hasTenantAll,
                canViewUnassigned,
                hasPipelineAll,
                hasRestrictedOverride,
                effectiveScope,
                callerTeamIds
            );
        }

        if (_currentUser.IsSystemProtectedAdmin)
        {
            provenanceParts.Add("System Protected Admin");
            return (
                true,
                true,
                false,
                true,
                RecordScopeNames.TenantAll,
                callerTeamIds
            );
        }

        var actionCodes = ResolveReadActionCodes(targetEntityType);
        var evaluator = _boundGrantEvaluator ?? new BoundGrantEvaluator();
        var ceiling = _currentUser.IsMembershipContext
            ? new GrantCeiling(ConfinedTenantId: tenantId, IsMembershipMode: true)
            : null;
        var rawGrants = _currentUser.BoundGrants;
        var resolvedScopes = new HashSet<RecordScopeKind>();

        foreach (var actionCode in actionCodes)
        {
            var effective = evaluator.Evaluate(
                rawGrants,
                actionCode,
                tenantId,
                ceiling: ceiling,
                utcNow: utcNow
            );

            foreach (var grant in effective.Grants)
            {
                resolvedScopes.Add(grant.RecordScope);
                if (!string.IsNullOrWhiteSpace(grant.Provenance.SourceLabel))
                {
                    provenanceParts.Add(
                        $"{grant.Provenance.SourceLabel} ({RecordScopeNames.ToCanonicalString(grant.RecordScope)})"
                    );
                }
            }

            if (!effective.HasAnyGrant && _currentUser.HasPermission(actionCode))
            {
                if (
                    _currentUser.PermissionRecordScopes.TryGetValue(actionCode, out var rawScope)
                    && RecordScopeNames.TryParse(rawScope, out var parsedScope)
                )
                {
                    resolvedScopes.Add(parsedScope);
                }
                else if (_currentUser.IsSuperAdmin)
                {
                    resolvedScopes.Add(RecordScopeKind.TenantAll);
                    provenanceParts.Add("Super Admin (tenant_all)");
                }
                else
                {
                    var owdScope = await ResolveTenantOwdDefaultScopeAsync(
                        tenantId,
                        targetEntityType,
                        ct
                    );
                    resolvedScopes.Add(owdScope);
                    provenanceParts.Add(
                        $"Organization Default ({RecordScopeNames.ToCanonicalString(owdScope)})"
                    );
                }
            }
        }

        var triageEval = evaluator.Evaluate(
            rawGrants,
            LeadsTriageUnassignedPermission,
            tenantId,
            ceiling: ceiling,
            utcNow: utcNow
        );
        if (triageEval.HasAnyGrant || _currentUser.HasPermission(LeadsTriageUnassignedPermission))
        {
            canViewUnassigned = true;
        }

        var overrideEval = evaluator.Evaluate(
            rawGrants,
            RestrictedPipelineOverridePermission,
            tenantId,
            ceiling: ceiling,
            utcNow: utcNow
        );
        if (
            overrideEval.HasAnyGrant
            || _currentUser.HasPermission(RestrictedPipelineOverridePermission)
        )
        {
            hasRestrictedOverride = true;
        }

        await ExpandOrgAndHierarchyScopesAsync(
            tenantId,
            callerUserId,
            resolvedScopes,
            callerTeamIds,
            teamIds,
            ownerIds,
            ct
        );

        if (resolvedScopes.Contains(RecordScopeKind.TenantAll))
        {
            hasTenantAll = true;
            canViewUnassigned = true;
        }

        if (resolvedScopes.Contains(RecordScopeKind.Unassigned))
        {
            canViewUnassigned = true;
        }

        if (resolvedScopes.Contains(RecordScopeKind.PipelineAll))
        {
            hasPipelineAll = true;
        }

        effectiveScope = SelectSummaryScopeLabel(
            resolvedScopes,
            teamIds.Count > 0 || ownerIds.Count > 0 || recordIds.Count > 0
        );

        return (
            hasTenantAll,
            canViewUnassigned,
            hasPipelineAll,
            hasRestrictedOverride,
            effectiveScope,
            callerTeamIds
        );
    }

    private async Task ExpandOrgAndHierarchyScopesAsync(
        Guid tenantId,
        Guid callerUserId,
        IReadOnlySet<RecordScopeKind> resolvedScopes,
        HashSet<Guid> callerTeamIds,
        HashSet<Guid> teamIds,
        HashSet<Guid> ownerIds,
        CancellationToken ct
    )
    {
        var needsTeamMembership =
            resolvedScopes.Contains(RecordScopeKind.Team)
            || resolvedScopes.Contains(RecordScopeKind.ManagedTeams)
            || resolvedScopes.Contains(RecordScopeKind.PipelineAll);

        if (needsTeamMembership && _teamMembershipReader is not null)
        {
            foreach (var tid in await _teamMembershipReader.GetMemberTeamIdsAsync(tenantId, callerUserId, ct))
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

        if (resolvedScopes.Contains(RecordScopeKind.ManagedTeams) && _teamMembershipReader is not null)
        {
            foreach (var tid in await _teamMembershipReader.GetLedTeamIdsAsync(tenantId, callerUserId, ct))
            {
                teamIds.Add(tid);
            }
        }

        if (resolvedScopes.Contains(RecordScopeKind.DirectReports) && _staffReader is not null)
        {
            foreach (var uid in await _staffReader.GetSubordinateUserIdsAsync(tenantId, callerUserId, maxDepth: 1, ct: ct))
            {
                ownerIds.Add(uid);
            }
        }

        if (resolvedScopes.Contains(RecordScopeKind.ReportingTree) && _staffReader is not null)
        {
            foreach (var uid in await _staffReader.GetSubordinateUserIdsAsync(tenantId, callerUserId, maxDepth: 10, ct: ct))
            {
                ownerIds.Add(uid);
            }
        }
    }
}
