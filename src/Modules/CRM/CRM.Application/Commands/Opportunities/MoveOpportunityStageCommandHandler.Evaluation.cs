using Core.Application.Common;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Stage transition workflow evaluation and authorization helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private async Task<(
        Error? Error,
        OpportunityStageTransitionKind Kind,
        bool UsedOverride,
        WorkflowEvaluationResult? EvalResult
    )> EvaluateStageTransitionAuthorizationAsync(
        CrmOpportunity opportunity,
        CrmPipeline pipeline,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string? effectiveReason,
        string? transitionId,
        CancellationToken ct
    )
    {
        var idxCurrent = currentStage != null ? stages.IndexOf(currentStage) : 0;
        var idxTarget = stages.IndexOf(targetStage);
        var isAdjacentForward = idxTarget == idxCurrent + 1;

        if (CRM.Application.Mapping.WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
        {
            var spec = CRM.Application.Mapping.WorkflowPipelineMapper.BuildSpec(
                pipeline,
                stages,
                out var referencedPerms
            );
            var grantedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var perm in referencedPerms)
            {
                if (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(perm))
                {
                    grantedPerms.Add(perm);
                }
            }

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

            var evalContext = new WorkflowEvaluationContext(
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

            var evalResult = _workflowEngine.EvaluateTransition(spec, evalContext);
            if (!evalResult.IsAllowed)
            {
                if (
                    string.Equals(
                        evalResult.ErrorCode,
                        "CRM_WORKFLOW_TRANSITION_LOCKED",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    if (
                        _currentUser.IsSystemProtectedAdmin
                        || _currentUser.HasPermission("crm.opportunities.stage.override")
                    )
                    {
                        if (
                            string.IsNullOrWhiteSpace(effectiveReason)
                            || effectiveReason.Length < 5
                        )
                        {
                            return (
                                Error.Validation(
                                    "CRM_OVERRIDE_REASON_REQUIRED",
                                    "An audited reason of at least 5 characters is required for locked workflow transitions."
                                ),
                                default,
                                false,
                                evalResult
                            );
                        }

                        var lockedOverrideKind =
                            idxTarget > idxCurrent
                                ? OpportunityStageTransitionKind.OverrideSkipForward
                                : OpportunityStageTransitionKind.OverrideBackward;
                        return (null, lockedOverrideKind, true, evalResult);
                    }

                    return (
                        Error.Forbidden(
                            "CRM_WORKFLOW_TRANSITION_LOCKED",
                            evalResult.ErrorMessage
                                ?? "This workflow transition is locked and requires override authorization."
                        ),
                        default,
                        false,
                        evalResult
                    );
                }

                var code = evalResult.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED";
                var msg = evalResult.ErrorMessage ?? "Workflow transition is not allowed.";

                if (string.Equals(targetStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                    && (string.Equals(code, "CRM_STAGE_EXIT_FIELD_REQUIRED", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(code, "CRM_STAGE_LOSS_REASON_REQUIRED", StringComparison.OrdinalIgnoreCase))
                    && (msg.Contains("lossReasonCode", StringComparison.OrdinalIgnoreCase)
                        || string.IsNullOrWhiteSpace(opportunity.LossReasonCode)))
                {
                    return (
                        Error.Validation(
                            "CRM_STAGE_LOSS_REASON_REQUIRED",
                            "A valid loss reason code is required when closing an opportunity as Lost."
                        ),
                        default,
                        false,
                        evalResult
                    );
                }

                if (
                    code
                    is "CRM_STAGE_OVERRIDE_FORBIDDEN"
                        or "CRM_TRANSITION_API_ONLY"
                        or "CRM_SEPARATION_OF_DUTIES"
                )
                {
                    return (Error.Forbidden(code, msg), default, false, evalResult);
                }

                return (Error.Validation(code, msg), default, false, evalResult);
            }

            var configuredKind =
                isAdjacentForward ? OpportunityStageTransitionKind.AdjacentForward
                : idxTarget > idxCurrent ? OpportunityStageTransitionKind.OverrideSkipForward
                : OpportunityStageTransitionKind.OverrideBackward;

            return (null, configuredKind, !isAdjacentForward, evalResult);
        }

        if (isAdjacentForward)
        {
            return (null, OpportunityStageTransitionKind.AdjacentForward, false, null);
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.opportunities.stage.override")
        )
        {
            return (
                Error.Forbidden(
                    "CRM_STAGE_OVERRIDE_FORBIDDEN",
                    "Skipping or moving stages backward requires the 'crm.opportunities.stage.override' permission."
                ),
                default,
                false,
                null
            );
        }

        if (string.IsNullOrWhiteSpace(effectiveReason) || effectiveReason.Length < 5)
        {
            return (
                Error.Validation(
                    "CRM_OVERRIDE_REASON_REQUIRED",
                    "An audited reason of at least 5 characters is required for stage overrides."
                ),
                default,
                false,
                null
            );
        }

        var overrideKind =
            idxTarget > idxCurrent
                ? OpportunityStageTransitionKind.OverrideSkipForward
                : OpportunityStageTransitionKind.OverrideBackward;

        return (null, overrideKind, true, null);
    }
}
