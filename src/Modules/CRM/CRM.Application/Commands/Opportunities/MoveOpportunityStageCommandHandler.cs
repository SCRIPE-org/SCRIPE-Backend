using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Handler for <see cref="MoveOpportunityStageCommand"/> that transitions an active opportunity across pipeline stages.
/// Supports unlimited transitions per stage (adjacent, non-adjacent, backward, and any-to-any transitions configured in <see cref="CrmPipeline.TransitionsJson"/>).
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
    : IRequestHandler<MoveOpportunityStageCommand, Result<CrmOpportunityDto>>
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
    private readonly IWorkflowEngine _workflowEngine;
    private readonly ICrmAccountPartyRefRepository? _accountPartyRefRepository;
    private readonly ICrmPartyReadService? _partyReadService;

    /// <summary>
    /// Initializes a new instance of the <see cref="MoveOpportunityStageCommandHandler"/> class.
    /// </summary>
    public MoveOpportunityStageCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmSalesActivityRepository? activityRepository = null,
        IWorkflowEngine? workflowEngine = null,
        ICrmAccountPartyRefRepository? accountPartyRefRepository = null,
        ICrmPartyReadService? partyReadService = null
    )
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
        _workflowEngine = workflowEngine ?? new UniversalWorkflowEngine();
        _accountPartyRefRepository = accountPartyRefRepository;
        _partyReadService = partyReadService;
    }

    /// <summary>
    /// Executes the opportunity stage transition with concurrency, stage gate, and workflow transition validation.
    /// </summary>
    public async Task<Result<CrmOpportunityDto>> Handle(
        MoveOpportunityStageCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.opportunities.stage")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.opportunities.stage."
            );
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
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );
        }

        var idempotencyKeyHash = CrmIdempotencyHelper.ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            ct
        );

        if (existingReceipt != null)
        {
            return await ReplayFromReceiptAsync(
                existingReceipt,
                payloadHash,
                opportunityId,
                tenantId.Value,
                callerUserId.Value,
                ct
            );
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
            ct
        );

        if (!canView)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion =
                opportunity.RowVersion != null
                    ? Convert.ToBase64String(opportunity.RowVersion)
                    : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The opportunity was modified by another operation."
                );
            }
        }

        var pipeline =
            await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
            ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var targetStage = ResolveTargetStage(stages, request.TargetStageKey);
        if (targetStage == null)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                $"Target stage '{request.TargetStageKey}' does not exist in pipeline."
            );
        }

        if (opportunity.IsClosed && targetStage.IsTerminalOutcome())
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_CLOSED",
                "Opportunity is already closed in a terminal outcome."
            );
        }

        var currentStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, opportunity.StageKey, StringComparison.OrdinalIgnoreCase)
        );

        var effectiveFromStageKey = opportunity.StageKey;
        if (currentStage == null)
        {
            if (opportunity.Status == OpportunityStatus.Won || string.Equals(opportunity.StageKey, "terminal-won", StringComparison.OrdinalIgnoreCase))
            {
                currentStage = stages.FirstOrDefault(s => string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase));
                effectiveFromStageKey = currentStage?.StageKey ?? "default.closed_won";
            }
            else if (opportunity.Status == OpportunityStatus.Lost || string.Equals(opportunity.StageKey, "terminal-lost", StringComparison.OrdinalIgnoreCase))
            {
                currentStage = stages.FirstOrDefault(s => string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase));
                effectiveFromStageKey = currentStage?.StageKey ?? "default.closed_lost";
            }
            else
            {
                currentStage = stages.FirstOrDefault();
                effectiveFromStageKey = currentStage?.StageKey ?? opportunity.StageKey;
            }
        }

        var fieldMutationError = await ApplyAndSnapshotStageGateFieldsAsync(
            opportunity,
            request,
            tenantId.Value,
            ct
        );
        if (fieldMutationError is not null)
        {
            return fieldMutationError;
        }

        var gateError = ValidateStageExitGates(opportunity, stages, currentStage, targetStage);
        if (gateError is not null)
        {
            return gateError;
        }

        var effectiveReason = !string.IsNullOrWhiteSpace(request.Reason)
            ? request.Reason.Trim()
            : (!string.IsNullOrWhiteSpace(request.StageTransitionNote)
                ? request.StageTransitionNote.Trim()
                : (!string.IsNullOrWhiteSpace(request.CloseNotes)
                    ? request.CloseNotes.Trim()
                    : request.LossReasonCode?.Trim()));

        var (transitionError, transitionKind, usedOverride, evalResult) =
            await EvaluateStageTransitionAuthorizationAsync(
                opportunity,
                pipeline,
                stages,
                currentStage,
                targetStage,
                effectiveFromStageKey,
                effectiveReason,
                request.TransitionId,
                ct
            );

        if (transitionError is not null)
        {
            return transitionError;
        }

        var fromStageKey = opportunity.StageKey;
        var fromStageLabelEn = opportunity.StageLabelEnSnapshot ?? currentStage?.LabelEn ?? fromStageKey;
        var fromStageLabelAr = opportunity.StageLabelArSnapshot ?? currentStage?.LabelAr;
        var utcNow = DateTime.UtcNow;
        var effectivePipelineVersion = pipeline.Version > 0 ? pipeline.Version : 1;
        var fromStatus = opportunity.Status;
        OpportunityStatus toStatus;

        if (opportunity.IsClosed)
        {
            opportunity.Reopen(
                targetStage.Id,
                targetStage.StageKey,
                targetStage.LabelEn,
                targetStage.LabelAr,
                effectivePipelineVersion
            );
            toStatus = OpportunityStatus.Open;
            transitionKind = OpportunityStageTransitionKind.Reopened;
        }
        else if (string.Equals(targetStage.StatusCategory, "done", StringComparison.OrdinalIgnoreCase))
        {
            if (!opportunity.PartyId.HasValue)
            {
                return Error.Validation(
                    "CRM_OPPORTUNITY_PARTY_REQUIRED",
                    "A verified Customer Account or Contact must be linked before closing an opportunity as Won."
                );
            }

            var closeNotes = !string.IsNullOrWhiteSpace(request.CloseNotes)
                ? request.CloseNotes.Trim()
                : (!string.IsNullOrWhiteSpace(effectiveReason) ? effectiveReason : "Closed Won via workflow transition");

            if (request.ActualAmount.HasValue && request.ActualAmount.Value > 0)
            {
                opportunity.EstimatedAmount = request.ActualAmount.Value;
            }

            opportunity.StageId = targetStage.Id;
            opportunity.StageKey = targetStage.StageKey;
            opportunity.StageLabelEnSnapshot = targetStage.LabelEn;
            opportunity.StageLabelArSnapshot = targetStage.LabelAr;
            opportunity.PipelineVersionSnapshot = effectivePipelineVersion;

            opportunity.CloseWon(
                closeNotes: closeNotes,
                closedAtUtc: utcNow,
                closedByUserId: callerUserId.Value,
                dealKind: opportunity.DealKind != default ? opportunity.DealKind : DealKind.NewBusiness,
                hqOutcomeKind: null,
                targetExistingTenantId: null,
                approvalEvidenceRef: null
            );
            toStatus = OpportunityStatus.Won;
        }
        else if (string.Equals(targetStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase))
        {
            var lossCode = !string.IsNullOrWhiteSpace(request.LossReasonCode)
                ? request.LossReasonCode.Trim()
                : (!string.IsNullOrWhiteSpace(request.Reason) ? request.Reason.Trim() : null);

            if (string.IsNullOrWhiteSpace(lossCode))
            {
                return Error.Validation(
                    "CRM_STAGE_LOSS_REASON_REQUIRED",
                    "A valid loss reason code is required when closing an opportunity as Lost."
                );
            }

            if (lossCode.Contains("competitor", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(request.CompetitorName))
            {
                return Error.Validation(
                    "CRM_STAGE_COMPETITOR_REQUIRED",
                    "Competitor name is required when lost to a competitor."
                );
            }

            opportunity.StageId = targetStage.Id;
            opportunity.StageKey = targetStage.StageKey;
            opportunity.StageLabelEnSnapshot = targetStage.LabelEn;
            opportunity.StageLabelArSnapshot = targetStage.LabelAr;
            opportunity.PipelineVersionSnapshot = effectivePipelineVersion;

            opportunity.CloseLost(
                lossReasonCode: lossCode,
                competitorName: request.CompetitorName?.Trim(),
                closedAtUtc: utcNow,
                closedByUserId: callerUserId.Value,
                closeNotes: request.CloseNotes?.Trim() ?? effectiveReason
            );
            toStatus = OpportunityStatus.Lost;
        }
        else
        {
            opportunity.MoveStage(
                targetStage.Id,
                targetStage.StageKey,
                targetStage.LabelEn,
                targetStage.LabelAr,
                effectivePipelineVersion
            );
            toStatus = OpportunityStatus.Open;
        }

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opportunity.Id,
            PipelineId = pipeline.Id,
            PipelineVersion = effectivePipelineVersion,
            FromStageKey = fromStageKey,
            ToStageKey = targetStage.StageKey,
            FromStageLabelEnSnapshot = fromStageLabelEn,
            FromStageLabelArSnapshot = fromStageLabelAr,
            ToStageLabelEnSnapshot = targetStage.LabelEn,
            ToStageLabelArSnapshot = targetStage.LabelAr,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            TransitionKind = transitionKind,
            UsedStageOverride = usedOverride,
            Reason = effectiveReason,
            ActorUserId = callerUserId.Value,
            OccurredAtUtc = utcNow,
        };

        _opportunityRepository.AddStageHistory(history);

        await ExecuteWorkflowPostActionsAsync(
            opportunity,
            targetStage,
            evalResult,
            tenantId.Value,
            callerUserId.Value,
            utcNow,
            ct
        );

        await AppendStageMovedActivityIfEnabledAsync(
            opportunity,
            targetStage,
            fromStageKey,
            fromStageLabelEn,
            transitionKind,
            usedOverride,
            effectiveReason,
            request,
            tenantId.Value,
            callerUserId.Value,
            utcNow,
            evalResult,
            ct
        );

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var dto = CrmOpportunityDtoMapper.MapToDto(
            opportunity,
            restrictedFields,
            _idEncryption,
            isReplay: false
        );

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
            ExpiresAtUtc = utcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var raceResult = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            payloadHash,
            winningReceipt =>
                ReplayFromReceiptAsync(
                    winningReceipt,
                    payloadHash,
                    opportunityId,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                ),
            ct
        );

        if (raceResult.HasValue)
        {
            return raceResult.Value;
        }

        return dto;
    }
}
