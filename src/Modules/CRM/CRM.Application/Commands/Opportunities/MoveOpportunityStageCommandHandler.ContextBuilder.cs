using CRM.Application.DTOs.Workflows;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Workflow evaluation context builder for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private async Task<WorkflowEvaluationContext> BuildOpportunityEvaluationContextAsync(
        CrmOpportunity opportunity,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string? effectiveReason,
        string? transitionId,
        HashSet<string> grantedPerms,
        CancellationToken ct
    )
    {
        var contactRoles = await _opportunityRepository.GetContactRolesAsync(opportunity.Id, ct);
        var committeeRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
        {
            committeeRoles.Add(opportunity.PrimaryContactRole.Trim());
        }
        if (contactRoles is { Count: > 0 })
        {
            foreach (var cr in contactRoles)
            {
                if (!string.IsNullOrWhiteSpace(cr.StakeholderRole))
                {
                    committeeRoles.Add(cr.StakeholderRole.Trim());
                }
            }
        }

        var recordFields = BuildOpportunityRecordFields(opportunity);

        var stageHistory = await _opportunityRepository.GetStageHistoryAsync(opportunity.Id, ct);
        var lastTransitionActorUserId = stageHistory
            ?.OrderByDescending(h => h.OccurredAtUtc)
            .FirstOrDefault()
            ?.ActorUserId;

        var visitedStageKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(fromStageKey))
        {
            visitedStageKeys.Add(fromStageKey);
        }
        if (stageHistory is { Count: > 0 })
        {
            foreach (var h in stageHistory)
            {
                if (!string.IsNullOrWhiteSpace(h.FromStageKey))
                    visitedStageKeys.Add(h.FromStageKey);
                if (!string.IsNullOrWhiteSpace(h.ToStageKey))
                    visitedStageKeys.Add(h.ToStageKey);
            }
        }
        if (
            recordFields.TryGetValue("visitedStageKeys", out var rawVisited)
            && !string.IsNullOrWhiteSpace(rawVisited)
        )
        {
            foreach (
                var k in rawVisited.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                visitedStageKeys.Add(k);
            }
        }

        var tenantId = opportunity.TenantId ?? _currentUser.EffectiveTenantId ?? Guid.Empty;
        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles =
            Array.Empty<CrmWorkflowRoleDefinition>();
        if (_settingsRepository is not null && tenantId != Guid.Empty)
        {
            var tenantSettings = await _settingsRepository.GetOrCreateTenantSettingsAsync(
                tenantId,
                ct
            );
            configuredRoles = CrmWorkflowPrincipalResolver.ParseConfiguredRoles(
                tenantSettings?.CustomFieldsConfigJson,
                _idEncryption
            );
        }

        var callerTeamIds = await CrmWorkflowTransitionGuard.ResolveCallerTeamIdsAsync(
            tenantId,
            _currentUser.Id,
            _teamMembershipReader,
            ct
        );
        var userRoles = CrmWorkflowPrincipalResolver.ResolveCallerWorkflowRoles(
            _currentUser,
            configuredRoles,
            _idEncryption,
            callerTeamIds
        );
        var isPipelineManager = await CrmWorkflowTransitionGuard.ResolveIsPipelineManagerAsync(
            _visibilityPolicy,
            tenantId,
            _currentUser.Id,
            opportunity.PipelineId,
            CrmGrantEntityType.Opportunity,
            ct
        );

        var (ownerManagerUserId, teamLeadUserId) =
            await CrmWorkflowPrincipalResolver.ResolveOrgPrincipalsAsync(
                tenantId,
                opportunity.OwnerUserId,
                opportunity.OwnerTeamId,
                _staffReader,
                _teamMembershipReader,
                ct
            );

        // Manager approval and role-based approval tokens must come from server-verified
        // override authority OR persisted payload-bound CrmApprovalDecision records — never from client strings.
        bool hasOverrideAuthority =
            _currentUser.IsSystemProtectedUser
            || _currentUser.HasPermission("crm.opportunities.stage.override");

        var (hasPersistedApproval, persistedApprovedRoles) =
            await CrmWorkflowPrincipalResolver.ResolveValidPersistedApprovalsAsync(
                _approvalRepository,
                tenantId,
                opportunity,
                fromStageKey,
                targetStage.StageKey,
                ct,
                configuredRoles
            );

        bool hasManagerApproval = hasOverrideAuthority || hasPersistedApproval;
        var approvedByRoles = new HashSet<string>(
            persistedApprovedRoles,
            StringComparer.OrdinalIgnoreCase
        );
        if (hasOverrideAuthority)
        {
            foreach (var r in userRoles)
            {
                approvedByRoles.Add(r);
            }
        }

        var allActivitiesCompleted = true;
        if (_activityRepository != null)
        {
            var activities = await _activityRepository.GetActivitiesByParentAsync(
                null,
                null,
                opportunity.Id,
                ct
            );
            if (activities is { Count: > 0 })
            {
                var workItemIds = activities
                    .Where(a => a.WorkItemRefId.HasValue && a.WorkItemRefId.Value != Guid.Empty)
                    .Select(a => a.WorkItemRefId!.Value)
                    .Distinct()
                    .ToList();

                if (workItemIds.Count > 0 && _followUpTaskService != null)
                {
                    var liveStatuses = await _followUpTaskService.GetWorkItemStatusesAsync(
                        workItemIds,
                        ct
                    );
                    if (liveStatuses.IsFailure)
                    {
                        allActivitiesCompleted = false;
                    }
                    else
                    {
                        foreach (var wiId in workItemIds)
                        {
                            if (
                                !liveStatuses.Value.TryGetValue(wiId, out var status)
                                || (
                                    !string.Equals(
                                        status,
                                        "Completed",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                    && !string.Equals(
                                        status,
                                        "Done",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                    && !string.Equals(
                                        status,
                                        "Cancelled",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                )
                            )
                            {
                                allActivitiesCompleted = false;
                                break;
                            }
                        }
                    }
                }

                if (
                    allActivitiesCompleted
                    && activities.Any(a =>
                        !a.WorkItemRefId.HasValue
                        && !string.IsNullOrWhiteSpace(a.MetadataJson)
                        && (
                            a.MetadataJson.Contains(
                                "\"status\":\"Open\"",
                                StringComparison.OrdinalIgnoreCase
                            )
                            || a.MetadataJson.Contains(
                                "\"isCompleted\":false",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                    )
                )
                {
                    allActivitiesCompleted = false;
                }
            }
        }

        // Query live CatalogPricing CPQ quote status (fails closed to false if CatalogPricing is unregistered).
        bool hasActiveQuote =
            _catalogQuoteLookupReader is not null
            && await _catalogQuoteLookupReader.HasActiveQuoteAsync(
                tenantId,
                opportunity.CanonicalContactId,
                opportunity.Id,
                DateTime.UtcNow,
                ct
            );

        return new WorkflowEvaluationContext(
            CurrentStageKey: fromStageKey,
            TargetStageKey: targetStage.StageKey,
            ActorUserId: _currentUser.Id,
            LastTransitionActorUserId: lastTransitionActorUserId,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: visitedStageKeys,
            HasVerifiedContact: opportunity.CanonicalContactId.HasValue,
            EstimatedAmount: opportunity.EstimatedAmount,
            TargetCloseDate: opportunity.TargetCloseDate,
            BuyingCommitteeRoles: committeeRoles.ToList(),
            AllActivitiesCompleted: allActivitiesCompleted,
            HasManagerApproval: hasManagerApproval,
            HasActiveQuote: hasActiveQuote,
            IsSystemOrApiTrigger: _currentUser.IsSystemProtectedUser,
            Reason: effectiveReason,
            AuditNote: effectiveReason,
            RecordFields: recordFields,
            RecordOwnerUserId: opportunity.OwnerUserId,
            RecordCreatorUserId: opportunity.CreatedBy,
            OwnerManagerUserId: ownerManagerUserId,
            TeamLeadUserId: teamLeadUserId,
            ApprovedByRoles: approvedByRoles,
            ValidateInputProvided: true,
            TransitionId: transitionId,
            IsPipelineManager: isPipelineManager
        );
    }
}
