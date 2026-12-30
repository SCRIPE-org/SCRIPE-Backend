using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handles creation of CRM leads with D4 ownership, tenant scoping, FLS projection, and atomic idempotency guarantees.
/// </summary>
public sealed partial class CreateLeadCommandHandler
    : IRequestHandler<CreateLeadCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IQuotaCounterService? _quotaCounterService;
    private readonly ICrmTenantReferenceGuard? _referenceGuard;
    private readonly ICrmPipelineRepository? _pipelineRepository;
    private readonly ITeamMembershipReader? _teamMembershipReader;

    public CreateLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IFeatureChecker? featureChecker = null,
        IQuotaCounterService? quotaCounterService = null,
        ICrmTenantReferenceGuard? referenceGuard = null,
        ICrmPipelineRepository? pipelineRepository = null,
        ITeamMembershipReader? teamMembershipReader = null
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _featureChecker = featureChecker;
        _quotaCounterService = quotaCounterService;
        _referenceGuard = referenceGuard;
        _pipelineRepository = pipelineRepository;
        _teamMembershipReader = teamMembershipReader;
    }

    public async Task<Result<CrmLeadDto>> Handle(CreateLeadCommand request, CancellationToken ct)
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

        if (!_currentUser.IsSystemProtectedUser && !_currentUser.HasPermission("crm.leads.create"))
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.leads.create."
            );

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length < 8 || idempotencyKey.Length > 128)
            return Error.Validation(
                "CRM_IDEMPOTENCY_KEY_INVALID",
                "Idempotency key must be between 8 and 128 characters."
            );

        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.leads.create",
            idempotencyKeyHash,
            ct
        );
        if (existingReceipt != null)
        {
            if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                return Error.Conflict(
                    "CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH",
                    "An idempotency key collision with mismatched payload was detected."
                );

            return await BuildReplayResponseAsync(
                existingReceipt,
                tenantId.Value,
                callerUserId.Value,
                ct
            );
        }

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

        var ownerResult = await CreateLeadContactResolutionHelper.ResolveOwnerAndTeamAsync(
            request,
            tenantId.Value,
            callerUserId.Value,
            _currentUser,
            _idEncryption,
            _referenceGuard,
            _teamMembershipReader,
            ct
        );
        if (ownerResult.IsFailure)
            return ownerResult.Error;

        CrmPipelineStage? initialLeadStage = null;
        if (_pipelineRepository != null)
        {
            var activeLeadPipeline = await _pipelineRepository.GetActivePipelineAsync("lead", ct);
            initialLeadStage = activeLeadPipeline
                ?.Stages.OrderBy(s => s.SortOrder)
                .FirstOrDefault();
        }

        var lead = CreateLeadContactResolutionHelper.BuildLeadEntity(
            request,
            tenantId.Value,
            ownerResult.Value.OwnerUserId,
            ownerResult.Value.OwnerTeamId,
            initialLeadStage
        );

        var quotaResult = await CrmLeadQuotaSettlementHelper.TryReserveLeadSlotAsync(
            _quotaCounterService,
            tenantId.Value,
            $"crm:lead:create:{lead.Id:N}:{idempotencyKeyHash[..12]}",
            _featureChecker,
            ct
        );
        if (quotaResult.IsFailure)
            return quotaResult.Error;
        var quotaReservation = quotaResult.Value;
        var quotaOutboxEventId = CrmLeadQuotaSettlementHelper.RecordTransitionEvent(
            lead,
            wasCounted: false,
            quotaReservation
        );

        await _leadRepository.AddAsync(lead, ct);
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var dto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);

        _idempotencyStore.AddReceipt(
            new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = "crm.leads.create",
                IdempotencyKeyHash = idempotencyKeyHash,
                PayloadHash = payloadHash,
                TargetEntityId = lead.Id,
                StatusCode = 201,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            }
        );

        bool savedPrimary;
        CrmIdempotencyReceipt? winningReceipt;
        Error? raceError;
        try
        {
            (savedPrimary, winningReceipt, raceError) =
                await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                    _unitOfWork,
                    _idempotencyStore,
                    tenantId.Value,
                    "crm.leads.create",
                    idempotencyKeyHash,
                    payloadHash,
                    ct
                );
        }
        catch
        {
            await CrmLeadQuotaSettlementHelper.ReleaseReservationAsync(
                _quotaCounterService,
                tenantId.Value,
                quotaReservation,
                CancellationToken.None
            );
            throw;
        }

        if (!savedPrimary)
        {
            await CrmLeadQuotaSettlementHelper.ReleaseReservationAsync(
                _quotaCounterService,
                tenantId.Value,
                quotaReservation,
                CancellationToken.None
            );

            if (raceError is not null)
                return raceError;
            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(
                    winningReceipt,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                );
        }

        await CrmLeadQuotaSettlementHelper.SettleAfterCommitAsync(
            _quotaCounterService,
            _leadRepository,
            tenantId.Value,
            wasCounted: false,
            isNowCounted: true,
            reservation: quotaReservation,
            outboxEventId: quotaOutboxEventId,
            throwOnFailure: false,
            ct: ct
        );

        return dto;
    }
}
