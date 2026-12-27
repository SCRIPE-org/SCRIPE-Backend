using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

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
        WorkflowEvaluationResult? evalResult,
        CancellationToken ct
    )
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
            CanonicalContactId = opportunity.CanonicalContactId,
            ActivityKind = SalesActivityKind.StageMoved,
            Summary = summary,
            BodyText = bodyParts.Count > 0 ? string.Join(" | ", bodyParts) : null,
            MetadataJson = JsonSerializer.Serialize(
                new
                {
                    fromStageKey,
                    toStageKey = targetStage.StageKey,
                    transitionKind = transitionKind.ToString(),
                    usedStageOverride = usedOverride,
                    primaryContactRole = opportunity.PrimaryContactRole,
                    solutionFitConfirmed = opportunity.SolutionFitConfirmed,
                    domainEventKey = evalResult?.DomainEventToEmit ?? "GenericEvent",
                    postActionsExecuted = evalResult?.PostActionsToExecute ?? Array.Empty<string>(),
                }
            ),
            ContainsPii = false,
            ActorUserId = callerUserId,
            ActorDisplaySnapshot = _currentUser.Username ?? "CRM User",
            OccurredAtUtc = utcNow,
            IsActive = true,
        };

        await _activityRepository.AddAsync(stageActivity, ct);
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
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
            ct
        );

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var replayDisplayNames =
            await CRM.Application.Common.CrmDisplayNameResolutionHelper.ResolveForOpportunitiesAsync(
                tenantId,
                [cached],
                _contactReadService,
                _accountContactRefRepository,
                _opportunityRepository,
                _tenantUserLookupReader,
                null,
                ct
            );
        return CrmOpportunityDtoMapper.MapToDto(
            cached,
            replayRestricted,
            _idEncryption,
            isReplay: true,
            replayDisplayNames.GetValueOrDefault(cached.Id)
        );
    }

    private static string ComputePayloadHash(MoveOpportunityStageCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            request.TargetStageKey,
            Reason = (request.Reason ?? request.StageTransitionNote)?.Trim(),
            CanonicalContactId = request.CanonicalContactId?.Trim(),
            AccountId = request.AccountId?.Trim(),
            request.EstimatedAmount,
            request.TargetCloseDate,
            PrimaryContactRole = request.PrimaryContactRole?.Trim(),
            request.SolutionFitConfirmed,
            ContactId = request.ContactId?.Trim(),
            OwnerUserId = request.OwnerUserId?.Trim(),
            request.DiscountPercent,
            NextStepSummary = request.NextStepSummary?.Trim(),
            CloseNotes = request.CloseNotes?.Trim(),
            LossReasonCode = request.LossReasonCode?.Trim(),
            CompetitorName = request.CompetitorName?.Trim(),
            request.ActualAmount,
            WinReasonCode = request.WinReasonCode?.Trim(),
            CustomFields = request.CustomFields != null
                ? request
                    .CustomFields.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => $"{kv.Key}:{kv.Value}")
                    .ToArray()
                : null,
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
