using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handles updating a CRM lead with optimistic concurrency, terminal status protection,
/// durable idempotency, any-to-any status transitions, and D4 Row-Level Security.
/// </summary>
public sealed partial class UpdateLeadCommandHandler
    : IRequestHandler<UpdateLeadCommand, Result<CrmLeadDto>>
{
    /// <summary>
    /// Operation key used for idempotency receipt persistence.
    /// </summary>
    public const string OperationKey = "crm.leads.update";

    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly ICrmOpportunityRepository? _opportunityRepository;
    private readonly ICrmPipelineRepository? _pipelineRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateLeadCommandHandler"/> class.
    /// </summary>
    public UpdateLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmIdempotencyStore? idempotencyStore = null,
        ICrmOpportunityRepository? opportunityRepository = null,
        ICrmPipelineRepository? pipelineRepository = null
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _idempotencyStore = idempotencyStore;
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
    }

    /// <summary>
    /// Validates and persists lead mutations and lifecycle stage transitions.
    /// </summary>
    public async Task<Result<CrmLeadDto>> Handle(UpdateLeadCommand request, CancellationToken ct)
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

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.leads.update"))
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.leads.update."
            );
        }

        var decryptedId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var trimmedKey = request.IdempotencyKey.Trim();
            if (trimmedKey.Length > 255)
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "IdempotencyKey cannot exceed 255 characters."
                );
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(trimmedKey);
            payloadHash = ComputePayloadHash(decryptedId.Value, request);

            if (_idempotencyStore is not null)
            {
                var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                    tenantId.Value,
                    OperationKey,
                    keyHash,
                    ct
                );

                if (existingReceipt is not null)
                {
                    if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                    {
                        return CrmIdempotencyHelper.PayloadMismatchError();
                    }

                    return await RehydrateReplayResponseAsync(
                        existingReceipt,
                        decryptedId.Value,
                        ct
                    );
                }
            }
        }

        var lead = await _leadRepository.GetByIdWithTrackingAsync(decryptedId.Value, ct)
            ?? await _leadRepository.GetByIdAsync(decryptedId.Value, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canUpdate = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.leads.update"],
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canUpdate)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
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

        if (request.TargetStatus is LeadStatus.Converted or LeadStatus.Disqualified)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Cannot transition lead directly to Converted or Disqualified via update; use the dedicated convert or qualify endpoints."
            );
        }

        if (request.EstimatedValue.HasValue && request.EstimatedValue.Value < 0m)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Estimated value cannot be negative.");
        }

        var isReopeningDisqualified =
            lead.Status == LeadStatus.Disqualified
            && (
                request.TargetStatus is LeadStatus.New or LeadStatus.Working or LeadStatus.Qualified
                || request.MarkWorking
            );
        var isRevertingConverted =
            lead.Status == LeadStatus.Converted
            && (
                request.TargetStatus is LeadStatus.New or LeadStatus.Working or LeadStatus.Qualified
                || request.MarkWorking
            );

        if (lead.Status == LeadStatus.Converted && !isRevertingConverted)
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                "Terminal leads cannot be modified."
            );
        }

        if (
            isRevertingConverted
            && !_currentUser.IsSystemProtectedAdmin
            && !(
                _currentUser.HasPermission("crm.opportunities.reopen")
                && _currentUser.HasPermission("crm.leads.qualify")
            )
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission (crm.opportunities.reopen and crm.leads.qualify) to revert a converted lead."
            );
        }

        if (lead.Status == LeadStatus.Disqualified && !isReopeningDisqualified)
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                "Terminal leads cannot be modified."
            );
        }

        if (
            isReopeningDisqualified
            && !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.leads.qualify")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission (crm.leads.qualify) to reopen a disqualified lead."
            );
        }

        if (
            isRevertingConverted
            && _opportunityRepository == null
            && lead.ConvertedOpportunityId.HasValue
        )
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                "Terminal leads cannot be modified."
            );
        }

        if (string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "ExpectedRowVersion is required for concurrency control."
            );
        }

        var currentBase64 =
            lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;
        if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
        {
            return Error.Conflict(
                "CRM_CONCURRENCY_CONFLICT",
                "The lead was modified by another operation."
            );
        }

        if (
            isRevertingConverted
            && lead.ConvertedOpportunityId.HasValue
            && _opportunityRepository != null
        )
        {
            var revertError = await TryRollbackConvertedOpportunityAsync(
                lead.ConvertedOpportunityId.Value,
                ct
            );
            if (revertError is not null)
            {
                return revertError;
            }
        }

        ApplyLeadFieldMutations(lead, request, callerUserId.Value, isRevertingConverted);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var responseDto = CrmLeadDtoMapper.MapToDto(
            lead,
            restrictedFields,
            _idEncryption,
            isReplay: false
        );

        if (!string.IsNullOrEmpty(keyHash) && _idempotencyStore is not null)
        {
            var replayDto = CrmLeadDtoMapper.MapToDto(
                lead,
                restrictedFields,
                _idEncryption,
                isReplay: true
            );
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = lead.Id,
                StatusCode = 200,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(replayDto),
                ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
                ReplayCount = 0,
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var raceOutcome = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            keyHash,
            payloadHash,
            winningReceipt => RehydrateReplayResponseAsync(winningReceipt, decryptedId.Value, ct),
            ct
        );

        if (raceOutcome.HasValue)
        {
            return raceOutcome.Value;
        }

        return responseDto;
    }
}
