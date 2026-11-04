using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Opportunities.Commands;

public sealed class MoveOpportunityStageCommandHandler : IRequestHandler<MoveOpportunityStageCommand, Result<CrmOpportunityDto>>
{
    private const string OperationKey = "crm.opportunities.stage";

    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmSalesActivityRepository? _activityRepository;

    public MoveOpportunityStageCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmSalesActivityRepository? activityRepository = null)
    {
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _activityRepository = activityRepository;
    }

    public async Task<Result<CrmOpportunityDto>> Handle(MoveOpportunityStageCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.stage"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.opportunities.stage.");
        }

        var decryptedId = _idEncryption.TryDecrypt(request.OpportunityId);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var opportunityId = decryptedId.Value;

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");
        }

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length is < 8 or > 128)
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_INVALID", "Idempotency key must be between 8 and 128 characters.");
        }

        var idempotencyKeyHash = CrmIdempotencyHelper.ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            ct);

        if (existingReceipt != null)
        {
            return await ReplayFromReceiptAsync(existingReceipt, payloadHash, opportunityId, tenantId.Value, callerUserId.Value, ct);
        }

        var opportunity = await _opportunityRepository.GetByIdWithTrackingAsync(opportunityId, ct);
        if (opportunity == null || opportunity.IsDeleted || opportunity.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            opportunity,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct);

        if (!canView)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion = opportunity.RowVersion != null ? Convert.ToBase64String(opportunity.RowVersion) : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The opportunity was modified by another operation.");
            }
        }

        if (opportunity.IsClosed)
        {
            return Error.Validation("CRM_OPPORTUNITY_CLOSED", "Cannot move stage on a closed opportunity.");
        }

        if (request.TargetStageKey is "default.closed_won" or "default.closed_lost")
        {
            return Error.Validation("CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT", "Closed Won and Closed Lost are terminal outcomes, use the close endpoint.");
        }

        var pipeline = await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
                       ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var targetStage = stages.FirstOrDefault(s => s.StageKey == request.TargetStageKey);
        if (targetStage == null)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", $"Target stage '{request.TargetStageKey}' does not exist in pipeline.");
        }

        var currentStage = stages.FirstOrDefault(s => s.StageKey == opportunity.StageKey) ?? stages.FirstOrDefault();

        // Apply optional stage gate fields provided during the transition modal
        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var decParty = _idEncryption.TryDecrypt(request.PartyId);
            if (decParty.HasValue && decParty.Value != Guid.Empty)
            {
                opportunity.PartyId = decParty.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAcc = _idEncryption.TryDecrypt(request.AccountId);
            if (decAcc.HasValue && decAcc.Value != Guid.Empty)
            {
                opportunity.AccountId = decAcc.Value;
            }
        }

        if (request.EstimatedAmount.HasValue)
        {
            if (request.EstimatedAmount.Value < 0m)
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "Estimated amount cannot be negative.");
            }

            opportunity.EstimatedAmount = request.EstimatedAmount.Value;
        }

        if (request.TargetCloseDate.HasValue)
        {
            opportunity.TargetCloseDate = request.TargetCloseDate.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.PrimaryContactRole))
        {
            opportunity.PrimaryContactRole = request.PrimaryContactRole.Trim();
        }

        if (request.SolutionFitConfirmed.HasValue)
        {
            opportunity.SolutionFitConfirmed = request.SolutionFitConfirmed.Value;
        }

        // Persist structured exit checklist snapshot on the opportunity
        var checklistDict = new Dictionary<string, object?>();
        if (!string.IsNullOrWhiteSpace(opportunity.ExitChecklistJson))
        {
            try
            {
                var existingDict = JsonSerializer.Deserialize<Dictionary<string, object?>>(opportunity.ExitChecklistJson);
                if (existingDict != null)
                {
                    foreach (var kv in existingDict)
                    {
                        checklistDict[kv.Key] = kv.Value;
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore legacy JSON format
            }
        }

        if (!string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
        {
            checklistDict["primaryContactRole"] = opportunity.PrimaryContactRole;
        }

        if (opportunity.SolutionFitConfirmed)
        {
            checklistDict["solutionFitConfirmed"] = true;
        }

        if (opportunity.PartyId.HasValue)
        {
            checklistDict["partyLinked"] = true;
        }

        if (checklistDict.Count > 0)
        {
            opportunity.ExitChecklistJson = JsonSerializer.Serialize(checklistDict);
        }

        // PD-1 Non-Bypassable Party Gate:
        var proposalStage = stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (proposalStage != null && targetStage.SortOrder >= proposalStage.SortOrder)
        {
            if (!opportunity.PartyId.HasValue)
            {
                return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "A verified canonical Party must be linked before advancing to Proposal, closing Won, or requesting fulfillment.");
            }
        }

        // Enforce configured RequiredExitFieldsJson across all traversed stages when moving forward (including stage skips)
        if (currentStage != null && targetStage.SortOrder > currentStage.SortOrder)
        {
            var traversedStages = stages
                .Where(s => s.SortOrder >= currentStage.SortOrder &&
                            s.SortOrder < targetStage.SortOrder &&
                            !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
                .OrderBy(s => s.SortOrder);

            foreach (var traversedStage in traversedStages)
            {
                try
                {
                    var exitFields = JsonSerializer.Deserialize<List<string>>(traversedStage.RequiredExitFieldsJson!);
                    if (exitFields is { Count: > 0 })
                    {
                        foreach (var field in exitFields)
                        {
                            if (string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase) && !opportunity.PartyId.HasValue)
                            {
                                return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", $"A verified Account or Contact must be linked before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "estimatedAmount", StringComparison.OrdinalIgnoreCase) &&
                                opportunity.EstimatedAmount <= 0m)
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Estimated Deal Amount is required before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "targetCloseDate", StringComparison.OrdinalIgnoreCase) &&
                                !opportunity.TargetCloseDate.HasValue)
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Target Close Date is required before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "primaryContactRole", StringComparison.OrdinalIgnoreCase) &&
                                string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Primary Contact Role is required before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "solutionFitConfirmed", StringComparison.OrdinalIgnoreCase) &&
                                !opportunity.SolutionFitConfirmed)
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Solution Fit Confirmed is required before exiting stage '{traversedStage.LabelEn}'.");
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                    // Ignore malformed JSON in legacy stage rows
                }
            }
        }

        var idxCurrent = currentStage != null ? stages.IndexOf(currentStage) : 0;
        var idxTarget = stages.IndexOf(targetStage);
        var isAdjacentForward = (idxTarget == idxCurrent + 1);
        bool usedOverride = false;
        OpportunityStageTransitionKind transitionKind;

        var effectiveReason = !string.IsNullOrWhiteSpace(request.Reason)
            ? request.Reason.Trim()
            : request.StageTransitionNote?.Trim();

        if (isAdjacentForward)
        {
            transitionKind = OpportunityStageTransitionKind.AdjacentForward;
        }
        else
        {
            if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.stage.override"))
            {
                return Error.Forbidden("CRM_STAGE_OVERRIDE_FORBIDDEN", "Skipping or moving stages backward requires the 'crm.opportunities.stage.override' permission.");
            }

            if (string.IsNullOrWhiteSpace(effectiveReason) || effectiveReason.Length < 5)
            {
                return Error.Validation("CRM_OVERRIDE_REASON_REQUIRED", "An audited reason of at least 5 characters is required for stage overrides.");
            }

            usedOverride = true;
            transitionKind = idxTarget > idxCurrent
                ? OpportunityStageTransitionKind.OverrideSkipForward
                : OpportunityStageTransitionKind.OverrideBackward;
        }

        var fromStageKey = opportunity.StageKey;
        var fromStageLabelEn = opportunity.StageLabelEnSnapshot;
        var fromStageLabelAr = opportunity.StageLabelArSnapshot;
        var utcNow = DateTime.UtcNow;

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opportunity.Id,
            PipelineId = pipeline.Id,
            PipelineVersion = 1,
            FromStageKey = fromStageKey,
            ToStageKey = targetStage.StageKey,
            FromStageLabelEnSnapshot = fromStageLabelEn,
            FromStageLabelArSnapshot = fromStageLabelAr,
            ToStageLabelEnSnapshot = targetStage.LabelEn,
            ToStageLabelArSnapshot = targetStage.LabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = transitionKind,
            UsedStageOverride = usedOverride,
            Reason = effectiveReason,
            ActorUserId = callerUserId.Value,
            OccurredAtUtc = utcNow
        };

        opportunity.MoveStage(targetStage.Id, targetStage.StageKey, targetStage.LabelEn, targetStage.LabelAr, 1);
        _opportunityRepository.AddStageHistory(history);

        if (_activityRepository != null)
        {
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
                TenantId = tenantId.Value,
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
                ActorUserId = callerUserId.Value,
                ActorDisplaySnapshot = _currentUser.Username ?? "CRM User",
                OccurredAtUtc = utcNow,
                IsActive = true
            };

            await _activityRepository.AddAsync(stageActivity, ct);
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        var dto = CrmOpportunityDtoMapper.MapToDto(opportunity, restrictedFields, _idEncryption, isReplay: false);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = OperationKey,
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = opportunity.Id,
            StatusCode = 200,
            ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
            ExpiresAtUtc = utcNow.AddDays(30)
        };

        _idempotencyStore.AddReceipt(receipt);

        var raceResult = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            payloadHash,
            winningReceipt => ReplayFromReceiptAsync(winningReceipt, payloadHash, opportunityId, tenantId.Value, callerUserId.Value, ct),
            ct);

        if (raceResult.HasValue)
        {
            return raceResult.Value;
        }

        return dto;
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
}
