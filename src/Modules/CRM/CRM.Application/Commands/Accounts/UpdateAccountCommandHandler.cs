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
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Handles <see cref="UpdateAccountCommand"/> with optimistic concurrency, D4 visibility, and idempotency.
/// </summary>
public sealed partial class UpdateAccountCommandHandler
    : IRequestHandler<UpdateAccountCommand, Result<CrmAccountDto>>
{
    public const string OperationKey = "crm.accounts.update";

    private readonly ICrmAccountContactRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmContactDirectoryReadService _contactReadService;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly CRM.Application.Abstractions.ICrmTenantReferenceGuard? _referenceGuard;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public UpdateAccountCommandHandler(
        ICrmAccountContactRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmContactDirectoryReadService contactReadService,
        ICrmIdempotencyStore? idempotencyStore = null,
        CRM.Application.Abstractions.ICrmTenantReferenceGuard? referenceGuard = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _contactReadService = contactReadService;
        _idempotencyStore = idempotencyStore;
        _referenceGuard = referenceGuard;
        _restrictedFieldsResolver = restrictedFieldsResolver;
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

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.accounts.update")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.accounts.update."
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

        var activeGrants = await _visibilityPolicy.ResolveActiveGrantsForActionsAsync(
            tenantId.Value,
            callerUserId.Value,
            DateTime.UtcNow,
            ["crm.accounts.update"],
            CrmGrantEntityType.Account,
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
            if (!decOwner.HasValue || decOwner.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_ACCOUNT_INVALID_OWNER",
                    "Invalid owner user identifier."
                );
            }

            if (_referenceGuard != null)
            {
                var ownerErr = await _referenceGuard.VerifyActiveUserAsync(
                    tenantId.Value,
                    decOwner.Value,
                    ct
                );
                if (ownerErr != null)
                {
                    return ownerErr;
                }
            }
            account.OwnerUserId = decOwner.Value;
        }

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

            if (_referenceGuard != null)
            {
                var teamErr = await _referenceGuard.VerifyActiveTeamAsync(
                    tenantId.Value,
                    decTeam.Value,
                    ct
                );
                if (teamErr != null)
                {
                    return teamErr;
                }
            }
            account.OwnerTeamId = decTeam.Value;
        }

        account.AdvanceRowVersion();
        account.ModifiedAt = DateTime.UtcNow;
        account.ModifiedBy = callerUserId.Value;

        _accountRepository.Update(account);

        CrmContactMaskedSummaryDto? contactSummary = null;
        try
        {
            contactSummary = await _contactReadService.GetContactSummaryAsync(account.CanonicalContactId, ct);
        }
        catch
        {
            // Graceful fallback
        }

        var accountRestrictedFields =
            _restrictedFieldsResolver is not null && !_currentUser.IsSystemProtectedUser
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.accounts", ct)
                : null;
        var responseDto = CrmAccountDtoMapper.MapToDto(
            account,
            _idEncryption,
            contactSummary,
            0,
            0,
            isReplay: false,
            restrictedFields: accountRestrictedFields
        );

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
}
