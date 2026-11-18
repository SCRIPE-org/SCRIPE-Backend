using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;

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
        var contactRoles = await _opportunityRepository.GetContactRolesAsync(
            opportunity.Id,
            ct
        );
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

        var stageHistory = await _opportunityRepository.GetStageHistoryAsync(
            opportunity.Id,
            ct
        );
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

        var userRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (_currentUser.Roles != null)
        {
            foreach (var r in _currentUser.Roles)
            {
                if (!string.IsNullOrWhiteSpace(r))
                    userRoles.Add(r.Trim());
            }
        }
        if (
            recordFields.TryGetValue("userRoles", out var rawUserRoles)
            && !string.IsNullOrWhiteSpace(rawUserRoles)
        )
        {
            foreach (
                var r in rawUserRoles.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                userRoles.Add(r);
            }
        }

        var approvedByRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (
            !string.IsNullOrWhiteSpace(opportunity.ApprovalEvidenceRef)
            || _currentUser.IsSystemProtectedAdmin
            || _currentUser.HasPermission("crm.opportunities.stage.override")
        )
        {
            foreach (var r in userRoles)
            {
                approvedByRoles.Add(r);
            }
        }

        if (
            !string.IsNullOrWhiteSpace(opportunity.ApprovalEvidenceRef)
            && recordFields.TryGetValue("approvedByRoles", out var rawApproved)
            && !string.IsNullOrWhiteSpace(rawApproved)
        )
        {
            foreach (
                var r in rawApproved.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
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

        bool hasManagerApproval =
            !string.IsNullOrWhiteSpace(opportunity.ApprovalEvidenceRef)
            || _currentUser.IsSystemProtectedAdmin
            || _currentUser.HasPermission("crm.opportunities.stage.override");

        bool hasActiveQuote;
        if (
            recordFields.TryGetValue("hasActiveQuote", out var rawActiveQuote)
            && bool.TryParse(rawActiveQuote, out var parsedActiveQuote)
        )
        {
            hasActiveQuote = parsedActiveQuote;
        }
        else
        {
            hasActiveQuote =
                (
                    recordFields.TryGetValue("quoteId", out var qId)
                    && !string.IsNullOrWhiteSpace(qId)
                )
                || (
                    recordFields.TryGetValue("custom:quoteId", out var cqId)
                    && !string.IsNullOrWhiteSpace(cqId)
                )
                || !string.IsNullOrWhiteSpace(opportunity.ApprovalEvidenceRef);
        }

        return new WorkflowEvaluationContext(
            CurrentStageKey: fromStageKey,
            TargetStageKey: targetStage.StageKey,
            ActorUserId: _currentUser.Id,
            LastTransitionActorUserId: lastTransitionActorUserId,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: visitedStageKeys,
            HasVerifiedParty: opportunity.PartyId.HasValue,
            EstimatedAmount: opportunity.EstimatedAmount,
            TargetCloseDate: opportunity.TargetCloseDate,
            BuyingCommitteeRoles: committeeRoles.ToList(),
            AllActivitiesCompleted: allActivitiesCompleted,
            HasManagerApproval: hasManagerApproval,
            HasActiveQuote: hasActiveQuote,
            IsSystemOrApiTrigger: _currentUser.IsSystemProtectedAdmin,
            Reason: effectiveReason,
            AuditNote: effectiveReason,
            RecordFields: recordFields,
            RecordOwnerUserId: opportunity.OwnerUserId,
            RecordCreatorUserId: opportunity.CreatedBy,
            ApprovedByRoles: approvedByRoles,
            ValidateInputProvided: true,
            TransitionId: transitionId
        );
    }
}
