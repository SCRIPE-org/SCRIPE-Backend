using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Handles <see cref="CreateAccountCommand"/> with PartyKernel resolution and idempotency protection.
/// </summary>
public sealed class CreateAccountCommandHandler
    : IRequestHandler<CreateAccountCommand, Result<CrmAccountDto>>
{
    private const string OperationKey = "crm.accounts.create";

    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICrmPartyWriteFacade? _partyWriteFacade;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy? _visibilityPolicy;

    public CreateAccountCommandHandler(
        ICrmAccountPartyRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService,
        ICrmIdempotencyStore? idempotencyStore = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        ICrmPartyWriteFacade? partyWriteFacade = null
    )
    {
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
        _idempotencyStore = idempotencyStore;
        _visibilityPolicy = visibilityPolicy;
        _partyWriteFacade = partyWriteFacade;
    }

    public async Task<Result<CrmAccountDto>> Handle(
        CreateAccountCommand request,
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

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
        if (_idempotencyStore is not null)
        {
            if (
                string.IsNullOrWhiteSpace(request.IdempotencyKey)
                || request.IdempotencyKey.Trim().Length is < 8 or > 128
            )
            {
                return Error.Validation(
                    "CRM_IDEMPOTENCY_KEY_REQUIRED",
                    "A valid Idempotency-Key header (8-128 characters) is required."
                );
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(request.IdempotencyKey.Trim());
            payloadHash = IdempotencyFingerprint.ComputeFromFields(
                request.PartyId,
                request.CommercialTierCode,
                request.PreferredCurrencyCode,
                request.CommercialNotes,
                request.OwnerUserId,
                request.OwnerTeamId,
                request.OrganizationNameEn,
                request.OrganizationNameAr,
                request.Email,
                request.Phone
            );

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

                return await BuildReplayResponseAsync(
                    existingReceipt,
                    request,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                );
            }
        }

        Guid? decryptedPartyId = null;
        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            decryptedPartyId = _idEncryption.TryDecrypt(request.PartyId);
        }
        else if (
            !string.IsNullOrWhiteSpace(request.OrganizationNameEn)
            && _partyWriteFacade != null
        )
        {
            var ensuredPartyId = await _partyWriteFacade.EnsureOrganizationPartyAsync(
                request.OrganizationNameEn.Trim(),
                request.OrganizationNameAr?.Trim(),
                ct
            );

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                await _partyWriteFacade.EnsureContactPointAsync(
                    ensuredPartyId,
                    "Email",
                    request.Email.Trim(),
                    true,
                    ct
                );
            }

            if (!string.IsNullOrWhiteSpace(request.Phone))
            {
                await _partyWriteFacade.EnsureContactPointAsync(
                    ensuredPartyId,
                    "Phone",
                    request.Phone.Trim(),
                    true,
                    ct
                );
            }

            decryptedPartyId = ensuredPartyId;
        }

        if (!decryptedPartyId.HasValue || decryptedPartyId.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_ACCOUNT_INVALID_PARTY",
                "A valid organization selection or organization name is required."
            );
        }

        var existing = await _accountRepository.GetByPartyIdAsync(decryptedPartyId.Value, ct);
        if (existing != null && existing.TenantId == tenantId.Value && !existing.IsDeleted)
        {
            return Error.Conflict(
                "CRM_ACCOUNT_ALREADY_EXISTS",
                "A commercial account already exists for this organization."
            );
        }

        var ownerUserId = callerUserId.Value;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (!decOwner.HasValue || decOwner.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_ACCOUNT_INVALID_OWNER",
                    "Invalid owner user identifier."
                );
            }
            ownerUserId = decOwner.Value;
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decTeam.HasValue || decTeam.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_ACCOUNT_INVALID_TEAM",
                    "Invalid owner team identifier."
                );
            }
            ownerTeamId = decTeam.Value;
        }

        var utcNow = DateTime.UtcNow;
        var account = new CrmAccountPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PartyId = decryptedPartyId.Value,
            PartyTypeSnapshot = PartyTypeSnapshot.Organization,
            CommercialTierCode = string.IsNullOrWhiteSpace(request.CommercialTierCode)
                ? "Standard"
                : request.CommercialTierCode.Trim(),
            PreferredCurrencyCode = string.IsNullOrWhiteSpace(request.PreferredCurrencyCode)
                ? "SAR"
                : request.PreferredCurrencyCode.Trim().ToUpperInvariant(),
            CommercialNotes = request.CommercialNotes?.Trim(),
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            CreatedAt = utcNow,
            CreatedBy = callerUserId.Value,
        };

        await _accountRepository.AddAsync(account, ct);

        var partySummary = await ResolvePartySummaryAsync(
            account.PartyId,
            request.OrganizationNameEn,
            request.OrganizationNameAr,
            ct
        );
        var dto = CrmAccountDtoMapper.MapToDto(
            account,
            _idEncryption,
            partySummary,
            0,
            0,
            isReplay: false
        );

        if (_idempotencyStore is not null)
        {
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = account.Id,
                StatusCode = 201,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
                ExpiresAtUtc = utcNow.AddHours(24),
                ReplayCount = 0,
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var (savedPrimary, winningReceipt, raceError) =
            await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId.Value,
                OperationKey,
                keyHash,
                payloadHash,
                ct
            );

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(
                    winningReceipt,
                    request,
                    tenantId.Value,
                    callerUserId.Value,
                    ct
                );
        }

        return CrmAccountDtoMapper.MapToDto(
            account,
            _idEncryption,
            partySummary,
            0,
            0,
            isReplay: false
        );
    }

    private async Task<Result<CrmAccountDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        CreateAccountCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (receipt.TargetEntityId.HasValue)
        {
            var existingAccount = await _accountRepository.GetByIdAsync(
                receipt.TargetEntityId.Value,
                ct
            );
            if (
                existingAccount is null
                || existingAccount.TenantId != tenantId
                || existingAccount.IsDeleted
            )
            {
                return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "Account not found.");
            }

            if (_visibilityPolicy is not null)
            {
                var canView = await _visibilityPolicy.CanViewRecordAsync(
                    existingAccount,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    DateTime.UtcNow,
                    CRM.Domain.Enums.CrmGrantEntityType.Account,
                    ct
                );
                if (!canView)
                {
                    return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "Account not found.");
                }
            }

            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            var summary = await ResolvePartySummaryAsync(
                existingAccount.PartyId,
                request.OrganizationNameEn,
                request.OrganizationNameAr,
                ct
            );
            return CrmAccountDtoMapper.MapToDto(
                existingAccount,
                _idEncryption,
                summary,
                0,
                0,
                isReplay: true
            );
        }

        var snapshot = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmAccountDto>(
            receipt.ResponsePayloadJson
        );
        if (snapshot is not null)
        {
            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return snapshot with { IsReplay = true };
        }

        return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "Account not found.");
    }

    private async Task<CrmPartyMaskedSummaryDto?> ResolvePartySummaryAsync(
        Guid partyId,
        string? fallbackNameEn,
        string? fallbackNameAr,
        CancellationToken ct
    )
    {
        CrmPartyMaskedSummaryDto? partySummary = null;
        try
        {
            partySummary = await _partyReadService.GetPartySummaryAsync(partyId, ct);
        }
        catch
        { /* Graceful fallback */
        }

        if (partySummary == null && !string.IsNullOrWhiteSpace(fallbackNameEn))
        {
            partySummary = new CrmPartyMaskedSummaryDto(
                partyId,
                fallbackNameEn.Trim(),
                fallbackNameAr?.Trim(),
                "Organization",
                true
            );
        }

        return partySummary;
    }
}
