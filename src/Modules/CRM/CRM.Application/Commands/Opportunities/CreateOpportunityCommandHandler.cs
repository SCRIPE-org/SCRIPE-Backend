using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Pipelines;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Handles <see cref="CreateOpportunityCommand"/> with idempotency, PD-1 contact gate enforcement, and stage history recording.
/// </summary>
public sealed partial class CreateOpportunityCommandHandler
    : IRequestHandler<CreateOpportunityCommand, Result<CrmOpportunityDto>>
{
    private const string OperationKey = "crm.opportunities.create";

    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmAccountContactRefRepository _accountContactRefRepository;
    private readonly ICrmContactOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IQuotaCounterService? _quotaCounterService;
    private readonly ICrmTenantReferenceGuard? _referenceGuard;
    private readonly ITeamMembershipReader? _teamMembershipReader;

    public CreateOpportunityCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmAccountContactRefRepository accountContactRefRepository,
        ICrmContactOperationCorrelationRepository correlationRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IFeatureChecker? featureChecker = null,
        IQuotaCounterService? quotaCounterService = null,
        ICrmTenantReferenceGuard? referenceGuard = null,
        ITeamMembershipReader? teamMembershipReader = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _accountContactRefRepository = accountContactRefRepository;
        _correlationRepository = correlationRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
        _referenceGuard = referenceGuard;
        _teamMembershipReader = teamMembershipReader;
    }

    public async Task<Result<CrmOpportunityDto>> Handle(
        CreateOpportunityCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.opportunities.create")
        )
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.opportunities.create."
            );

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length is < 8 or > 128)
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );

        var idempotencyKeyHash = CrmIdempotencyHelper.ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            ct
        );
        if (existingReceipt != null)
            return await ReplayFromReceiptAsync(
                existingReceipt,
                payloadHash,
                tenantId.Value,
                callerUserId.Value,
                ct
            );

        if (request.EstimatedAmount < 0m)
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Estimated amount cannot be negative."
            );

        if (request.TargetCloseDate.HasValue && request.TargetCloseDate.Value.Year <= 1900)
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Target close date must be a valid calendar date."
            );

        if (
            await CrmWriteFlsGuard.EnsureAllowedAsync(
                _restrictedFieldsResolver,
                _currentUser,
                request,
                ct
            ) is
            { } flsErr
        )
            return flsErr;

        var pipelineResult = await ResolveTargetPipelineAsync(
            request.PipelineId,
            tenantId.Value,
            callerUserId.Value,
            ct
        );
        if (pipelineResult.IsFailure)
            return pipelineResult.Error;
        var pipeline = pipelineResult.Value;
        var stageResult = CreateOpportunityStageAndContactHelper.ResolveInitialTargetStage(
            pipeline,
            request.TargetStageKey
        );
        if (stageResult.IsFailure)
            return stageResult.Error;
        var stage = stageResult.Value;

        var refsResult = await ResolveOpportunityReferencesAsync(
            request,
            tenantId.Value,
            callerUserId.Value,
            ct
        );
        if (refsResult.IsFailure)
            return refsResult.Error;
        var (canonicalContactId, accountId, leadId, ownerUserId, ownerTeamId) = refsResult.Value;

        var contactGateErr = CreateOpportunityStageAndContactHelper.ValidateProposalContactGate(
            pipeline,
            stage,
            canonicalContactId
        );
        if (contactGateErr != null)
            return contactGateErr;

        var exitValidation = ValidateTraversedExitFields(
            request,
            pipeline,
            stage.SortOrder,
            canonicalContactId
        );
        if (exitValidation.IsFailure)
            return exitValidation.Error;

        var quotaResult =
            await CreateOpportunityStageAndContactHelper.TryReserveOpportunityQuotaAsync(
                tenantId.Value,
                _featureChecker,
                _quotaCounterService,
                ct
            );
        if (quotaResult.IsFailure)
            return quotaResult.Error;
        var quotaReserved = quotaResult.Value;

        var (opportunity, history) = BuildOpportunityAndHistory(
            request,
            tenantId.Value,
            callerUserId.Value,
            pipeline,
            stage,
            canonicalContactId,
            accountId,
            leadId,
            ownerUserId,
            ownerTeamId
        );

        await EnsureOpportunityContactCorrelationAsync(tenantId.Value, opportunity.Id, canonicalContactId, ct);
        await _opportunityRepository.AddAsync(opportunity, ct);
        _opportunityRepository.AddStageHistory(history);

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

        _idempotencyStore.AddReceipt(
            new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = idempotencyKeyHash,
                PayloadHash = payloadHash,
                TargetEntityId = opportunity.Id,
                StatusCode = 201,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            }
        );

        CrmIdempotencyHelper.RaceRecoveryOutcome<CrmOpportunityDto> raceResult;
        try
        {
            raceResult = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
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
                        tenantId.Value,
                        callerUserId.Value,
                        ct
                    ),
                ct
            );
        }
        catch
        {
            if (quotaReserved && _quotaCounterService is not null)
                await _quotaCounterService.ReleaseReservationAsync(
                    tenantId.Value,
                    QuotaResourceTypes.CrmOpportunity,
                    CancellationToken.None
                );
            throw;
        }

        if (raceResult.HasValue)
        {
            if (quotaReserved && _quotaCounterService is not null)
                await _quotaCounterService.ReleaseReservationAsync(
                    tenantId.Value,
                    QuotaResourceTypes.CrmOpportunity,
                    ct
                );
            return raceResult.Value;
        }

        if (quotaReserved && _quotaCounterService is not null)
            await _quotaCounterService.ConfirmReservationAsync(
                tenantId.Value,
                QuotaResourceTypes.CrmOpportunity,
                ct
            );

        return dto;
    }
}
