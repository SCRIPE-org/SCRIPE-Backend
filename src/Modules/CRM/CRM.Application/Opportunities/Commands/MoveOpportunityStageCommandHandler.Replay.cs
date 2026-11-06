using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Activity timeline logging, idempotent replay, and payload hashing helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private async Task AppendStageMovedActivityIfEnabledAsync(
        CrmOpportunity opportunity,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string fromStageLabelEn,
        OpportunityStageTransitionKind transitionKind,
        bool usedOverride,
        string? effectiveReason,
        MoveOpportunityStageCommand request,
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CancellationToken ct)
    {
        if (_activityRepository == null)
        {
            return;
        }

        var summary = $"Stage transitioned: {fromStageLabelEn} → {targetStage.LabelEn}";
        var bodyParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(effectiveReason))
        {
            bodyParts.Add(effectiveReason);
        }
        if (!string.IsNullOrWhiteSpace(request.PrimaryContactRole))
        {
            bodyParts.Add($"Primary Contact Role: {request.PrimaryContactRole.Trim()}");
        }
        if (request.SolutionFitConfirmed == true)
        {
            bodyParts.Add("Solution Fit Confirmed: Yes");
        }

        var stageActivity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunity.Id,
            AccountId = opportunity.AccountId,
            LeadId = opportunity.LeadId,
            PartyId = opportunity.PartyId,
            ActivityKind = SalesActivityKind.StageMoved,
            Summary = summary,
            BodyText = bodyParts.Count > 0 ? string.Join(" | ", bodyParts) : null,
            MetadataJson = JsonSerializer.Serialize(new
            {
                fromStageKey,
                toStageKey = targetStage.StageKey,
                transitionKind = transitionKind.ToString(),
                usedStageOverride = usedOverride,
                primaryContactRole = opportunity.PrimaryContactRole,
                solutionFitConfirmed = opportunity.SolutionFitConfirmed
            }),
            ContainsPii = false,
            ActorUserId = callerUserId,
            ActorDisplaySnapshot = _currentUser.Username ?? "CRM User",
            OccurredAtUtc = utcNow,
            IsActive = true
        };

        await _activityRepository.AddAsync(stageActivity, ct);
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct)
    {
        if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
        {
            return CrmIdempotencyHelper.PayloadMismatchError();
        }

        var cached = await _opportunityRepository.GetByIdAsync(opportunityId, ct);
        if (cached == null || cached.IsDeleted || cached.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cached,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct);

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        return CrmOpportunityDtoMapper.MapToDto(cached, replayRestricted, _idEncryption, isReplay: true);
    }

    private static string ComputePayloadHash(MoveOpportunityStageCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            request.TargetStageKey,
            Reason = (request.Reason ?? request.StageTransitionNote)?.Trim(),
            PartyId = request.PartyId?.Trim(),
            AccountId = request.AccountId?.Trim(),
            request.EstimatedAmount,
            request.TargetCloseDate,
            PrimaryContactRole = request.PrimaryContactRole?.Trim(),
            request.SolutionFitConfirmed
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }

    private async Task<(Error? Error, OpportunityStageTransitionKind Kind, bool UsedOverride)> EvaluateStageTransitionAuthorizationAsync(
        CrmOpportunity opportunity,
        CrmPipeline pipeline,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string? effectiveReason,
        CancellationToken ct)
    {
        var idxCurrent = currentStage != null ? stages.IndexOf(currentStage) : 0;
        var idxTarget = stages.IndexOf(targetStage);
        var isAdjacentForward = idxTarget == idxCurrent + 1;

        if (CRM.Application.Workflows.WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
        {
            var spec = CRM.Application.Workflows.WorkflowPipelineMapper.BuildSpec(pipeline, stages, out var referencedPerms);
            var grantedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var perm in referencedPerms)
            {
                if (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(perm))
                {
                    grantedPerms.Add(perm);
                }
            }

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

            var evalContext = new CRM.Application.Workflows.WorkflowEvaluationContext(
                CurrentStageKey: fromStageKey,
                TargetStageKey: targetStage.StageKey,
                ActorUserId: _currentUser.Id,
                LastTransitionActorUserId: null,
                UserPermissions: grantedPerms,
                HasVerifiedParty: opportunity.PartyId.HasValue,
                EstimatedAmount: opportunity.EstimatedAmount,
                TargetCloseDate: opportunity.TargetCloseDate,
                BuyingCommitteeRoles: committeeRoles.ToList(),
                AllActivitiesCompleted: true,
                HasManagerApproval: true,
                HasActiveQuote: true,
                IsSystemOrApiTrigger: _currentUser.IsSystemProtectedAdmin,
                Reason: effectiveReason,
                AuditNote: effectiveReason,
                RecordFields: recordFields,
                ValidateInputProvided: true);

            var evalResult = _workflowEngine.EvaluateTransition(spec, evalContext);
            if (!evalResult.IsAllowed)
            {
                if (string.Equals(evalResult.ErrorCode, "CRM_WORKFLOW_TRANSITION_LOCKED", StringComparison.OrdinalIgnoreCase))
                {
                    if (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission("crm.opportunities.stage.override"))
                    {
                        if (string.IsNullOrWhiteSpace(effectiveReason) || effectiveReason.Length < 5)
                        {
                            return (Error.Validation("CRM_OVERRIDE_REASON_REQUIRED", "An audited reason of at least 5 characters is required for locked workflow transitions."), default, false);
                        }

                        var lockedOverrideKind = idxTarget > idxCurrent
                            ? OpportunityStageTransitionKind.OverrideSkipForward
                            : OpportunityStageTransitionKind.OverrideBackward;
                        return (null, lockedOverrideKind, true);
                    }

                    return (Error.Forbidden("CRM_WORKFLOW_TRANSITION_LOCKED", evalResult.ErrorMessage ?? "This workflow transition is locked and requires override authorization."), default, false);
                }

                var code = evalResult.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED";
                var msg = evalResult.ErrorMessage ?? "Workflow transition is not allowed.";
                if (code is "CRM_STAGE_OVERRIDE_FORBIDDEN" or "CRM_TRANSITION_API_ONLY" or "CRM_SEPARATION_OF_DUTIES")
                {
                    return (Error.Forbidden(code, msg), default, false);
                }

                return (Error.Validation(code, msg), default, false);
            }

            var configuredKind = isAdjacentForward
                ? OpportunityStageTransitionKind.AdjacentForward
                : idxTarget > idxCurrent
                    ? OpportunityStageTransitionKind.OverrideSkipForward
                    : OpportunityStageTransitionKind.OverrideBackward;

            return (null, configuredKind, !isAdjacentForward);
        }

        if (isAdjacentForward)
        {
            return (null, OpportunityStageTransitionKind.AdjacentForward, false);
        }

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.stage.override"))
        {
            return (Error.Forbidden("CRM_STAGE_OVERRIDE_FORBIDDEN", "Skipping or moving stages backward requires the 'crm.opportunities.stage.override' permission."), default, false);
        }

        if (string.IsNullOrWhiteSpace(effectiveReason) || effectiveReason.Length < 5)
        {
            return (Error.Validation("CRM_OVERRIDE_REASON_REQUIRED", "An audited reason of at least 5 characters is required for stage overrides."), default, false);
        }

        var overrideKind = idxTarget > idxCurrent
            ? OpportunityStageTransitionKind.OverrideSkipForward
            : OpportunityStageTransitionKind.OverrideBackward;

        return (null, overrideKind, true);
    }
}
