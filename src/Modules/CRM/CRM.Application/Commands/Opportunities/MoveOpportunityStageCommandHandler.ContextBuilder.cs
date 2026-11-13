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

        var approvedByRoles = new HashSet<string>(userRoles, StringComparer.OrdinalIgnoreCase);
        if (
            recordFields.TryGetValue("approvedByRoles", out var rawApproved)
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
        if (
            recordFields.TryGetValue("allActivitiesCompleted", out var rawAllCompleted)
            && bool.TryParse(rawAllCompleted, out var parsedAllCompleted)
        )
        {
            allActivitiesCompleted = parsedAllCompleted;
        }
        else if (
            recordFields.TryGetValue("hasOpenSubtasks", out var rawOpenSubtasks)
            && string.Equals(rawOpenSubtasks, "true", StringComparison.OrdinalIgnoreCase)
        )
        {
            allActivitiesCompleted = false;
        }
        else if (_activityRepository != null)
        {
            var activities = await _activityRepository.GetActivitiesByParentAsync(
                null,
                null,
                opportunity.Id,
                ct
            );
            if (activities is { Count: > 0 })
            {
                allActivitiesCompleted = !activities.Any(a =>
                    !string.IsNullOrWhiteSpace(a.MetadataJson)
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
                );
            }
        }

        bool hasManagerApproval;
        if (
            recordFields.TryGetValue("hasManagerApproval", out var rawMgrApproval)
            && bool.TryParse(rawMgrApproval, out var parsedMgrApproval)
        )
        {
            hasManagerApproval = parsedMgrApproval;
        }
        else
        {
            hasManagerApproval =
                !string.IsNullOrWhiteSpace(opportunity.ApprovalEvidenceRef)
                || _currentUser.IsSystemProtectedAdmin
                || _currentUser.HasPermission("crm.opportunities.stage.override")
                || approvedByRoles.Count > 0;
        }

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
                || !string.IsNullOrWhiteSpace(opportunity.ApprovalEvidenceRef)
                || opportunity.SolutionFitConfirmed;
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
