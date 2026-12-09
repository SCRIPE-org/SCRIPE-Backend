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
    private readonly ICrmContactPartyRefRepository? _contactPartyRefRepository;
    private readonly ICrmTenantUserLookupReader? _tenantUserLookupReader;
    private readonly ICrmFollowUpTaskService? _followUpTaskService;
    private readonly ICrmSettingsRepository? _settingsRepository;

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
        ICrmPartyReadService? partyReadService = null,
        ICrmContactPartyRefRepository? contactPartyRefRepository = null,
        ICrmTenantUserLookupReader? tenantUserLookupReader = null,
        ICrmFollowUpTaskService? followUpTaskService = null,
        ICrmSettingsRepository? settingsRepository = null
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
        _contactPartyRefRepository = contactPartyRefRepository;
        _tenantUserLookupReader = tenantUserLookupReader;
        _followUpTaskService = followUpTaskService;
        _settingsRepository = settingsRepository;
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

        var flsErr = await CrmWriteFlsGuard.EnsureAllowedAsync(
            _restrictedFieldsResolver,
            _currentUser,
            request,
            ct
        );
        if (flsErr is not null)
        {
            return flsErr;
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

        var pipeline = await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
            ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var (targetStage, currentStage, effectiveFromStageKey, stageResolutionError) =
            ResolveStages(pipeline, opportunity, request.TargetStageKey);
        if (stageResolutionError is not null || targetStage is null)
        {
            return stageResolutionError
                ?? Error.Validation("CRM_VALIDATION_FAILED", "Target stage is invalid.");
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

        var hasConfiguredTransitions = WorkflowPipelineMapper.HasConfiguredTransitions(pipeline);
        var dealContactRoles = await _opportunityRepository.GetContactRolesAsync(
            opportunity.Id,
            ct
        );
        var tenantSettings =
            _settingsRepository != null
                ? await _settingsRepository.GetOrCreateTenantSettingsAsync(tenantId.Value, ct)
                : null;
        var requireVerifiedPartyOnProposal =
            tenantSettings?.RequireVerifiedPartyOnProposal ?? true;
        var isAdvisoryStageGates = string.Equals(
            tenantSettings?.StageGateStrictness,
            "advisory",
            StringComparison.OrdinalIgnoreCase
        );
        var canBypassAdvisoryGates =
            isAdvisoryStageGates
            && (
                _currentUser.IsSystemProtectedAdmin
                || _currentUser.HasPermission("crm.opportunities.stage.override")
            );
        var gateError = ValidateStageExitGates(
            opportunity,
            stages,
            currentStage,
            targetStage,
            hasConfiguredTransitions,
            hasDealContactRole: dealContactRoles.Count > 0,
            requireVerifiedPartyOnProposal: requireVerifiedPartyOnProposal,
            allowAdvisoryGateBypass: canBypassAdvisoryGates
        );
        if (gateError is not null)
        {
            return gateError;
        }

        var userProvidedReason = !string.IsNullOrWhiteSpace(request.Reason)
            ? request.Reason.Trim()
            : (
                !string.IsNullOrWhiteSpace(request.StageTransitionNote)
                    ? request.StageTransitionNote.Trim()
                    : (
                        !string.IsNullOrWhiteSpace(request.CloseNotes)
                            ? request.CloseNotes.Trim()
                            : (
                                !string.IsNullOrWhiteSpace(request.LossReasonCode)
                                    ? request.LossReasonCode.Trim()
                                    : null
                            )
                    )
            );

        var effectiveReason = userProvidedReason ?? "Moved stage via Kanban drag-and-drop";

        var (transitionError, transitionKind, usedOverride, evalResult) =
            await EvaluateStageTransitionAuthorizationAsync(
                opportunity,
                pipeline,
                stages,
                currentStage,
                targetStage,
                effectiveFromStageKey,
                userProvidedReason,
                effectiveReason,
                request.TransitionId,
                ct
            );

        if (transitionError is not null)
        {
            return transitionError;
        }

        var fromStageKey = opportunity.StageKey;
        var fromStageLabelEn = opportunity.StageLabelEnSnapshot
            ?? currentStage?.LabelEn
            ?? fromStageKey;
        var fromStageLabelAr = opportunity.StageLabelArSnapshot ?? currentStage?.LabelAr;
        var utcNow = DateTime.UtcNow;
        var fromStatus = opportunity.Status;

        var executionError = await ExecuteStageChangeAndPostActionsAsync(
            opportunity,
            pipeline,
            targetStage,
            request,
            fromStageKey,
            fromStageLabelEn,
            fromStageLabelAr,
            fromStatus,
            transitionKind,
            usedOverride,
            effectiveReason,
            evalResult,
            tenantId.Value,
            callerUserId.Value,
            utcNow,
            ct
        );

        if (executionError is not null)
        {
            return executionError;
        }

        return await FinalizeOpportunityResponseAsync(
            opportunity,
            opportunityId,
            tenantId.Value,
            callerUserId.Value,
            idempotencyKeyHash,
            payloadHash,
            utcNow,
            ct
        );
    }
}
