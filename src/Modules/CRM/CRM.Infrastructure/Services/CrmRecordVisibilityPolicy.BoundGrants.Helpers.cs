using Core.Application.Authorization;
using CRM.Application.Authorization;
using CRM.Domain.Enums;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Hierarchy descendant resolution and specialized Bound Grant permission helpers
/// for <see cref="CrmRecordVisibilityPolicy"/>.
/// </summary>
public sealed partial class CrmRecordVisibilityPolicy
{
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
            isWriteAction,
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

    private async Task<bool> EvaluateBoundPermissionAsync(
        IBoundGrantEvaluator evaluator,
        IReadOnlyList<BoundGrant> rawGrants,
        string permissionCode,
        Guid tenantId,
        GrantCeiling? ceiling,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        IReadOnlySet<Guid>? hierarchyDescendants = null;
        if (_dataScopeService is not null)
        {
            var accessible = await _dataScopeService.GetAccessibleTenantIdsAsync(
                permissionCode,
                ct
            );
            if (accessible is { Count: > 0 })
            {
                hierarchyDescendants = accessible.ToHashSet();
            }
        }

        return evaluator
            .Evaluate(
                rawGrants,
                permissionCode,
                tenantId,
                ceiling: ceiling,
                callerHierarchyDescendants: hierarchyDescendants,
                utcNow: utcNow
            )
            .HasAnyGrant;
    }
}
