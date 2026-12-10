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
    public Task<CrmActiveGrants> ResolveActiveGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    ) =>
        ResolveActiveGrantsInternalAsync(
            tenantId,
            callerUserId,
            utcNow,
            ResolveReadActionCodes(targetEntityType),
            isWriteAction: false,
            targetEntityType,
            ct
        );

    public Task<CrmActiveGrants> ResolveActiveGrantsForActionsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        IReadOnlyCollection<string> actionCodes,
        CrmGrantEntityType? targetEntityType = null,
        CancellationToken ct = default
    )
    {
        var normalized = actionCodes
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var isWriteAction = normalized.Length > 0 && !normalized.All(IsReadActionCode);
        var effectiveActions =
            normalized.Length > 0 ? normalized : ResolveReadActionCodes(targetEntityType);

        return ResolveActiveGrantsInternalAsync(
            tenantId,
            callerUserId,
            utcNow,
            effectiveActions,
            isWriteAction,
            targetEntityType,
            ct
        );
    }

    private async Task<CrmActiveGrants> ResolveActiveGrantsInternalAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        IReadOnlyCollection<string> actionCodes,
        bool isWriteAction,
        CrmGrantEntityType? targetEntityType,
        CancellationToken ct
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
            actionCodes,
            isWriteAction,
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
                isWriteAction,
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

    private static bool IsReadActionCode(string actionCode) =>
        actionCode.EndsWith(".read", StringComparison.OrdinalIgnoreCase)
        || actionCode.EndsWith(".view", StringComparison.OrdinalIgnoreCase);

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
        IReadOnlyCollection<string> actionCodes,
        bool isWriteAction,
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
                else if (isWriteAction)
                {
                    // Fail-closed: read-only Organization-Wide Default visibility must never
                    // implicitly escalate write/stage/assign permissions beyond own records.
                    resolvedScopes.Add(RecordScopeKind.Own);
                    provenanceParts.Add("Write Default (own)");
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
}
