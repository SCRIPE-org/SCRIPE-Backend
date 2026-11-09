using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
        IWorkflowEngine? workflowEngine = null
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

        if (opportunity.IsClosed)
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_CLOSED",
                "Cannot move stage on a closed opportunity."
            );
        }

        if (CrmPipelineStage.IsLegacyTerminalStageKey(request.TargetStageKey))
        {
            return Error.Validation(
                "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT",
                "Closed Won and Closed Lost are terminal outcomes, use the close endpoint."
            );
        }

        var pipeline =
            await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
            ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var targetStage = stages.FirstOrDefault(s => s.StageKey == request.TargetStageKey);
        if (targetStage == null)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                $"Target stage '{request.TargetStageKey}' does not exist in pipeline."
            );
        }

        if (targetStage.IsTerminalOutcome())
        {
            return Error.Validation(
                "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT",
                "Terminal stages (done/lost) must be finalized through the close endpoint."
            );
        }

        var currentStage =
            stages.FirstOrDefault(s => s.StageKey == opportunity.StageKey)
            ?? stages.FirstOrDefault();

        var fieldMutationError = ApplyAndSnapshotStageGateFields(opportunity, request);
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
            : request.StageTransitionNote?.Trim();

        var (transitionError, transitionKind, usedOverride, evalResult) =
            await EvaluateStageTransitionAuthorizationAsync(
                opportunity,
                pipeline,
                stages,
                currentStage,
                targetStage,
                opportunity.StageKey,
                effectiveReason,
                ct
            );

        if (transitionError is not null)
        {
            return transitionError;
        }

        var fromStageKey = opportunity.StageKey;
        var fromStageLabelEn = opportunity.StageLabelEnSnapshot;
        var fromStageLabelAr = opportunity.StageLabelArSnapshot;
        var utcNow = DateTime.UtcNow;
        var effectivePipelineVersion = pipeline.Version > 0 ? pipeline.Version : 1;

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
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = transitionKind,
            UsedStageOverride = usedOverride,
            Reason = effectiveReason,
            ActorUserId = callerUserId.Value,
            OccurredAtUtc = utcNow,
        };

        opportunity.MoveStage(
            targetStage.Id,
            targetStage.StageKey,
            targetStage.LabelEn,
            targetStage.LabelAr,
            effectivePipelineVersion
        );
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
