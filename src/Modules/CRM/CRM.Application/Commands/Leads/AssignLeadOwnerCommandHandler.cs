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
/// Handles assigning owner user or team to a CRM lead with optimistic concurrency,
/// durable idempotency, and D4 RLS.
/// </summary>
public sealed class AssignLeadOwnerCommandHandler
    : IRequestHandler<AssignLeadOwnerCommand, Result<CrmLeadDto>>
{
    public const string OperationKey = "crm.leads.assign_owner";

    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmIdempotencyStore? _idempotencyStore;

    public AssignLeadOwnerCommandHandler(
        ICrmLeadRepository leadRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICrmIdempotencyStore? idempotencyStore = null
    )
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _idempotencyStore = idempotencyStore;
    }

    public async Task<Result<CrmLeadDto>> Handle(
        AssignLeadOwnerCommand request,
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

        var decryptedLeadId = _idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedLeadId.HasValue || decryptedLeadId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var decryptedOwnerId = _idEncryption.TryDecrypt(request.OwnerUserId);
        if (!decryptedOwnerId.HasValue || decryptedOwnerId.Value == Guid.Empty)
        {
            return Error.Validation("CRM_INVALID_USER_ID", "Target owner user ID is invalid.");
        }

        Guid? decryptedTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            decryptedTeamId = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decryptedTeamId.HasValue || decryptedTeamId.Value == Guid.Empty)
            {
                return Error.Validation("CRM_INVALID_TEAM_ID", "Target team ID is invalid.");
            }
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
            payloadHash = ComputePayloadHash(
                decryptedLeadId.Value,
                decryptedOwnerId.Value,
                decryptedTeamId,
                request
            );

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
                        decryptedLeadId.Value,
                        ct
                    );
                }
            }
        }

        var lead = await _leadRepository.GetByIdAsync(decryptedLeadId.Value, ct);
        if (lead == null || lead.IsDeleted)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var callerTeamIds = Array.Empty<Guid>();
        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canView)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        // Optimistic concurrency check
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

        lead.AssignOwner(decryptedOwnerId.Value, decryptedTeamId);
        lead.RowVersion = Guid.NewGuid().ToByteArray();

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
            winningReceipt =>
                RehydrateReplayResponseAsync(winningReceipt, decryptedLeadId.Value, ct),
            ct
        );

        if (raceOutcome.HasValue)
        {
            return raceOutcome.Value;
        }

        return responseDto;
    }

    private async Task<Result<CrmLeadDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackLeadId,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmLeadDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto with { IsReplay = true });
        }

        var targetId = receipt.TargetEntityId ?? fallbackLeadId;
        var existingLead = await _leadRepository.GetByIdAsync(targetId, ct);
        if (existingLead is not null)
        {
            var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "crm.leads",
                ct
            );
            return Result.Replay(
                CrmLeadDtoMapper.MapToDto(
                    existingLead,
                    restrictedFields,
                    _idEncryption,
                    isReplay: true
                )
            );
        }

        return Error.NotFound("NotFound", "Lead was not found.");
    }

    private static string ComputePayloadHash(
        Guid leadId,
        Guid ownerUserId,
        Guid? ownerTeamId,
        AssignLeadOwnerCommand request
    )
    {
        var raw = string.Join(
            "|",
            leadId.ToString("N"),
            ownerUserId.ToString("N"),
            ownerTeamId?.ToString("N") ?? string.Empty,
            request.AssignmentReason?.Trim() ?? string.Empty
        );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
