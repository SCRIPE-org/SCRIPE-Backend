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
/// Handler for <see cref="CloseOpportunityCommand"/> that closes an active opportunity as Won or Lost.
/// </summary>
public sealed partial class CloseOpportunityCommandHandler
    : IRequestHandler<CloseOpportunityCommand, Result<CrmOpportunityDto>>
{
    private const string OperationKey = "crm.opportunities.close";

    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmSalesActivityRepository? _activityRepository;
    private readonly ICrmPipelineRepository? _pipelineRepository;
    private readonly ICrmSettingsRepository? _settingsRepository;
    private readonly IWorkflowEngine _workflowEngine;
    private readonly CrmStageGovernanceDependencies? _governanceDependencies;

    /// <summary>
    /// Initializes a new instance of the <see cref="CloseOpportunityCommandHandler"/> class.
    /// </summary>
    public CloseOpportunityCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmSalesActivityRepository? activityRepository = null,
        ICrmPipelineRepository? pipelineRepository = null,
        ICrmSettingsRepository? settingsRepository = null,
        IWorkflowEngine? workflowEngine = null,
        CrmStageGovernanceDependencies? governanceDependencies = null
    )
    {
        _opportunityRepository = opportunityRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _activityRepository = activityRepository;
        _pipelineRepository = pipelineRepository;
        _settingsRepository = settingsRepository;
        _workflowEngine = workflowEngine ?? new UniversalWorkflowEngine();
        _governanceDependencies = governanceDependencies;
    }

    /// <summary>
    /// Validates closure prerequisites (including PD-1 verified Party gate on Won) and records closure state and history.
    /// </summary>
    public async Task<Result<CrmOpportunityDto>> Handle(
        CloseOpportunityCommand request,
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
            && !_currentUser.HasPermission("crm.opportunities.close")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.opportunities.close."
            );
        }

        var isPlatformOrHq =
            _currentUser.IsSystemProtectedAdmin
            || _currentUser.HasPermission("provider.sales.fulfillment.request");

        if (
            !isPlatformOrHq
            && (
                request.HqOutcomeKind.HasValue
                || !string.IsNullOrWhiteSpace(request.ApprovalEvidenceRef)
            )
        )
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "HQ outcome kind and approval evidence reference require provider sales fulfillment authorization."
            );
        }

        if (
            request.HqOutcomeKind == HqOutcomeKind.ExistingTenantExpansion
            && string.IsNullOrWhiteSpace(request.TargetExistingTenantId)
        )
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Target existing tenant ID is required when HQ outcome kind is ExistingTenantExpansion."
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

        var canClose = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            opportunity,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.opportunities.close"],
            CrmGrantEntityType.Opportunity,
            ct
        );

        if (!canClose)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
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

        if (opportunity.IsClosed)
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_ALREADY_CLOSED",
                "Opportunity is already closed."
            );
        }

        if (request.Outcome is not (OpportunityStatus.Won or OpportunityStatus.Lost))
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Outcome must be Won or Lost.");
        }

        var closedAtUtc = DateTime.UtcNow;
        var closeError = await ApplyOutcomeAndHistoryAsync(
            opportunity,
            request,
            tenantId.Value,
            callerUserId.Value,
            closedAtUtc,
            ct
        );
        if (closeError is not null)
        {
            return closeError;
        }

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
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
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
