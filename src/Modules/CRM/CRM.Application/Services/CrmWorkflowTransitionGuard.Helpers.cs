using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Approval-token, principal-context, activity-gate, and error-mapping helpers for
/// <see cref="CrmWorkflowTransitionGuard"/>.
/// </summary>
public static partial class CrmWorkflowTransitionGuard
{
    public static (bool HasApproval, HashSet<string> ApprovedRoles) ResolveLeadApprovalTokens(
        ICurrentUser currentUser,
        CrmLead lead,
        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles,
        HashSet<string> callerWorkflowRoles,
        Guid? ownerManagerUserId,
        Guid? teamLeadUserId,
        bool isPipelineManager
    )
    {
        var hasOverrideAuthority =
            currentUser.IsSystemProtectedAdmin
            || currentUser.HasPermission("crm.opportunities.stage.override");
        if (hasOverrideAuthority)
        {
            return (
                true,
                new HashSet<string>(callerWorkflowRoles, StringComparer.OrdinalIgnoreCase)
            );
        }

        var approved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!currentUser.HasPermission("crm.approvals.decide"))
        {
            return (false, approved);
        }

        var amount = lead.EstimatedValue ?? 0m;
        if (currentUser.Id.HasValue)
        {
            if (ownerManagerUserId.HasValue && currentUser.Id.Value == ownerManagerUserId.Value)
                approved.Add("principal:record.owner_manager");
            if (teamLeadUserId.HasValue && currentUser.Id.Value == teamLeadUserId.Value)
                approved.Add("principal:record.team_lead");
            if (lead.OwnerUserId.HasValue && currentUser.Id.Value == lead.OwnerUserId.Value)
                approved.Add("principal:record.owner");
        }
        if (isPipelineManager)
        {
            approved.Add("principal:pipeline.manager");
        }

        foreach (var roleKey in callerWorkflowRoles)
        {
            if (
                CrmWorkflowPrincipalResolver.DoesRoleChainCoverAmount(
                    roleKey,
                    configuredRoles,
                    amount
                )
            )
            {
                approved.Add(roleKey);
            }
        }

        return (approved.Count > 0, approved);
    }

    internal static string MapLeadStatusToCanonicalStageKey(LeadStatus status) =>
        status switch
        {
            LeadStatus.Working => "lead.working",
            LeadStatus.Qualified => "lead.qualified",
            LeadStatus.Converted => "lead.converted",
            LeadStatus.Disqualified => "lead.disqualified",
            _ => "lead.new",
        };

    internal static async Task<IReadOnlyList<CrmWorkflowRoleDefinition>> LoadConfiguredRolesAsync(
        Guid tenantId,
        ICrmSettingsRepository? settingsRepository,
        IIdEncryptionService idEncryption,
        CancellationToken ct
    )
    {
        if (settingsRepository is null || tenantId == Guid.Empty)
        {
            return Array.Empty<CrmWorkflowRoleDefinition>();
        }

        var settings = await settingsRepository.GetOrCreateTenantSettingsAsync(tenantId, ct);
        return CrmWorkflowPrincipalResolver.ParseConfiguredRoles(
            settings?.CustomFieldsConfigJson,
            idEncryption
        );
    }

    internal static async Task<IReadOnlyCollection<Guid>?> ResolveCallerTeamIdsAsync(
        Guid tenantId,
        Guid? callerUserId,
        ITeamMembershipReader? teamMembershipReader,
        CancellationToken ct
    )
    {
        if (
            teamMembershipReader is null
            || tenantId == Guid.Empty
            || !callerUserId.HasValue
            || callerUserId.Value == Guid.Empty
        )
        {
            return null;
        }

        return await teamMembershipReader.GetMemberTeamIdsAsync(tenantId, callerUserId.Value, ct);
    }

    internal static async Task<bool> ResolveIsPipelineManagerAsync(
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        Guid tenantId,
        Guid? callerUserId,
        Guid? pipelineId,
        CrmGrantEntityType entityType,
        CancellationToken ct
    )
    {
        if (
            visibilityPolicy is null
            || tenantId == Guid.Empty
            || !callerUserId.HasValue
            || callerUserId.Value == Guid.Empty
            || !pipelineId.HasValue
            || pipelineId.Value == Guid.Empty
        )
        {
            return false;
        }

        var grants = await visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId.Value,
            DateTime.UtcNow,
            entityType,
            ct
        );
        return grants?.ManagedPipelineIds?.Contains(pipelineId.Value) ?? false;
    }

    private static HashSet<string> CollectGrantedPermissions(
        ICurrentUser currentUser,
        IEnumerable<string> referencedPerms
    )
    {
        var granted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var perm in referencedPerms)
        {
            if (currentUser.IsSystemProtectedAdmin || currentUser.HasPermission(perm))
            {
                granted.Add(perm);
            }
        }
        return granted;
    }

    private static async Task<bool> AreOpportunityActivitiesCompletedAsync(
        Guid opportunityId,
        ICrmSalesActivityRepository? activityRepository,
        ICrmFollowUpTaskService? followUpTaskService,
        CancellationToken ct
    )
    {
        if (activityRepository is null)
        {
            return true;
        }

        var activities = await activityRepository.GetActivitiesByParentAsync(
            null,
            null,
            opportunityId,
            ct
        );
        if (activities is null || activities.Count == 0)
        {
            return true;
        }

        var workItemIds = activities
            .Where(a => a.WorkItemRefId.HasValue && a.WorkItemRefId.Value != Guid.Empty)
            .Select(a => a.WorkItemRefId!.Value)
            .Distinct()
            .ToList();
        if (workItemIds.Count > 0 && followUpTaskService is not null)
        {
            var statuses = await followUpTaskService.GetWorkItemStatusesAsync(workItemIds, ct);
            if (statuses.IsFailure)
            {
                return false;
            }

            foreach (var wiId in workItemIds)
            {
                if (
                    !statuses.Value.TryGetValue(wiId, out var status)
                    || (
                        !string.Equals(status, "Completed", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(status, "Done", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    return false;
                }
            }
        }

        return !activities.Any(a =>
            !a.WorkItemRefId.HasValue
            && !string.IsNullOrWhiteSpace(a.MetadataJson)
            && (
                a.MetadataJson.Contains("\"status\":\"Open\"", StringComparison.OrdinalIgnoreCase)
                || a.MetadataJson.Contains(
                    "\"isCompleted\":false",
                    StringComparison.OrdinalIgnoreCase
                )
            )
        );
    }

    private static Error MapBlockedError(
        WorkflowEvaluationResult evalResult,
        string fallbackCode,
        string fallbackMsg
    )
    {
        var code = evalResult.ErrorCode ?? fallbackCode;
        var msg = evalResult.ErrorMessage ?? fallbackMsg;
        return
            code
                is "CRM_WORKFLOW_TRANSITION_LOCKED"
                    or "CRM_STAGE_OVERRIDE_FORBIDDEN"
                    or "CRM_TRANSITION_API_ONLY"
                    or "CRM_SEPARATION_OF_DUTIES"
                    or "CRM_APPROVAL_REQUIRED"
                    or "CRM_APPROVAL_THRESHOLD_EXCEEDED"
            ? Error.Forbidden(code, msg)
            : Error.Validation(code, msg);
    }
}
