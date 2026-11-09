using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Handles <see cref="UpdateAccountCommand"/> with optimistic concurrency, D4 visibility, and idempotency.
/// </summary>
public sealed class UpdateAccountCommandHandler
    : IRequestHandler<UpdateAccountCommand, Result<CrmAccountDto>>
{
    public const string OperationKey = "crm.accounts.update";

    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICrmIdempotencyStore? _idempotencyStore;

    public UpdateAccountCommandHandler(
        ICrmAccountPartyRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService,
        ICrmIdempotencyStore? idempotencyStore = null
    )
    {
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
        _idempotencyStore = idempotencyStore;
    }

    public async Task<Result<CrmAccountDto>> Handle(
        UpdateAccountCommand request,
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

        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_ACCOUNT_INVALID_ID",
                "A valid account identifier is required."
            );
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

        var account = await _accountRepository.GetByIdWithTrackingAsync(decryptedId.Value, ct);
        if (account == null || account.TenantId != tenantId.Value || account.IsDeleted)
        {
            return Error.NotFound(
                "CRM_ACCOUNT_NOT_FOUND",
                "The specified commercial account does not exist."
            );
        }

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            null,
            ct
        );

        if (
            !_visibilityPolicy.IsVisible(
                account,
                tenantId.Value,
                callerUserId.Value,
                Array.Empty<Guid>(),
                activeGrants
            )
        )
        {
            return Error.Forbidden(
                "CRM_ACCOUNT_ACCESS_DENIED",
                "You do not have permission to modify this account."
            );
        }

        // Concurrency token validation
        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && account.RowVersion != null)
        {
            var currentBase64 = Convert.ToBase64String(account.RowVersion);
            if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The account was modified by another operation. Please refresh and retry."
                );
            }
        }

        if (request.CommercialTierCode != null)
        {
            account.CommercialTierCode = request.CommercialTierCode.Trim();
        }

        if (request.PreferredCurrencyCode != null)
        {
            account.PreferredCurrencyCode = request.PreferredCurrencyCode.Trim().ToUpperInvariant();
        }

        if (request.CommercialNotes != null)
        {
            account.CommercialNotes = request.CommercialNotes.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (decOwner.HasValue && decOwner.Value != Guid.Empty)
            {
                account.OwnerUserId = decOwner.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (decTeam.HasValue && decTeam.Value != Guid.Empty)
            {
                account.OwnerTeamId = decTeam.Value;
            }
        }

        account.AdvanceRowVersion();
        account.ModifiedAt = DateTime.UtcNow;
        account.ModifiedBy = callerUserId.Value;

        _accountRepository.Update(account);

        CrmPartyMaskedSummaryDto? partySummary = null;
        try
        {
            partySummary = await _partyReadService.GetPartySummaryAsync(account.PartyId, ct);
        }
        catch
        {
            // Graceful fallback
        }

        var responseDto = CrmAccountDtoMapper.MapToDto(account, _idEncryption, partySummary, 0, 0);

        if (!string.IsNullOrEmpty(keyHash) && _idempotencyStore is not null)
        {
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = account.Id,
                StatusCode = 200,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(responseDto),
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

    private async Task<Result<CrmAccountDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackAccountId,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmAccountDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto);
        }

        var targetId = receipt.TargetEntityId ?? fallbackAccountId;
        var existingAccount = await _accountRepository.GetByIdWithTrackingAsync(targetId, ct);
        if (existingAccount is not null)
        {
            CrmPartyMaskedSummaryDto? partySummary = null;
            try
            {
                partySummary = await _partyReadService.GetPartySummaryAsync(
                    existingAccount.PartyId,
                    ct
                );
            }
            catch
            {
                // Graceful fallback
            }

            return Result.Replay(
                CrmAccountDtoMapper.MapToDto(existingAccount, _idEncryption, partySummary, 0, 0)
            );
        }

        return Error.NotFound(
            "CRM_ACCOUNT_NOT_FOUND",
            "The specified commercial account does not exist."
        );
    }

    private static string ComputePayloadHash(Guid accountId, UpdateAccountCommand request)
    {
        var raw = string.Join(
            "|",
            accountId.ToString("N"),
            request.CommercialTierCode?.Trim() ?? string.Empty,
            request.PreferredCurrencyCode?.Trim().ToUpperInvariant() ?? string.Empty,
            request.CommercialNotes?.Trim() ?? string.Empty,
            request.OwnerUserId?.Trim() ?? string.Empty,
            request.OwnerTeamId?.Trim() ?? string.Empty
        );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
