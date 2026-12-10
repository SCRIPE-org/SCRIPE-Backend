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
            return (true, true, false, true, RecordScopeNames.TenantAll, callerTeamIds);
        }

        var evaluator = _boundGrantEvaluator ?? new BoundGrantEvaluator();
        var patAllowedActions = _currentUser.IsPersonalAccessToken
            ? _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;
        GrantCeiling? ceiling =
            (_currentUser.IsMembershipContext || _currentUser.IsPersonalAccessToken)
                ? new GrantCeiling(
                    AllowedActionCodes: patAllowedActions,
                    ConfinedTenantId: _currentUser.IsMembershipContext ? tenantId : null,
                    IsMembershipMode: _currentUser.IsMembershipContext
                )
                : null;
        var rawGrants = _currentUser.BoundGrants;
        var resolvedScopes = new HashSet<RecordScopeKind>();

        foreach (var actionCode in actionCodes)
        {
            IReadOnlySet<Guid>? actionHierarchy = null;
            if (_dataScopeService is not null)
            {
                var accessible = await _dataScopeService.GetAccessibleTenantIdsAsync(
                    actionCode,
                    ct
                );
                if (accessible is { Count: > 0 })
                {
                    actionHierarchy = accessible.ToHashSet();
                }
            }

            var effective = evaluator.Evaluate(
                rawGrants,
                actionCode,
                tenantId,
                ceiling: ceiling,
                callerHierarchyDescendants: actionHierarchy,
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

        if (targetEntityType is null or CrmGrantEntityType.Lead)
        {
            canViewUnassigned = await EvaluateBoundPermissionAsync(
                evaluator,
                rawGrants,
                LeadsTriageUnassignedPermission,
                tenantId,
                ceiling,
                utcNow,
                ct
            );
        }

        hasRestrictedOverride = await EvaluateBoundPermissionAsync(
            evaluator,
            rawGrants,
            RestrictedPipelineOverridePermission,
            tenantId,
            ceiling,
            utcNow,
            ct
        );

        await ExpandOrgAndHierarchyScopesAsync(
            tenantId,
            callerUserId,
            resolvedScopes,
            isWriteAction,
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

        if (
            (targetEntityType is null or CrmGrantEntityType.Lead)
            && resolvedScopes.Contains(RecordScopeKind.Unassigned)
        )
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
