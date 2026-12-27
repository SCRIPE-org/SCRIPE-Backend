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
/// Handles <see cref="CreateAccountCommand"/> with Contacts resolution and idempotency protection.
/// </summary>
public sealed partial class CreateAccountCommandHandler
    : IRequestHandler<CreateAccountCommand, Result<CrmAccountDto>>
{
    private const string OperationKey = "crm.accounts.create";

    private readonly ICrmAccountContactRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmContactDirectoryReadService _contactReadService;
    private readonly ICrmContactDirectoryWriteFacade? _contactWriteFacade;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy? _visibilityPolicy;
    private readonly CRM.Application.Abstractions.ICrmTenantReferenceGuard? _referenceGuard;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public CreateAccountCommandHandler(
        ICrmAccountContactRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmContactDirectoryReadService contactReadService,
        ICrmIdempotencyStore? idempotencyStore = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        ICrmContactDirectoryWriteFacade? contactWriteFacade = null,
        CRM.Application.Abstractions.ICrmTenantReferenceGuard? referenceGuard = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _contactReadService = contactReadService;
        _idempotencyStore = idempotencyStore;
        _visibilityPolicy = visibilityPolicy;
        _contactWriteFacade = contactWriteFacade;
        _referenceGuard = referenceGuard;
        _restrictedFieldsResolver = restrictedFieldsResolver;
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

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.accounts.create")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.accounts.create."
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
                request.CanonicalContactId,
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

        var decryptedContactId = await EnsureContactIdAsync(request, ct);

        if (!decryptedContactId.HasValue || decryptedContactId.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_ACCOUNT_INVALID_CONTACT",
                "A valid organization selection or organization name is required."
            );
        }

        var existing = await _accountRepository.GetByContactIdAsync(decryptedContactId.Value, ct);
        if (existing != null && existing.TenantId == tenantId.Value && !existing.IsDeleted)
        {
            return Error.Conflict(
                "CRM_ACCOUNT_ALREADY_EXISTS",
                "A commercial account already exists for this organization."
            );
        }

        if (!string.IsNullOrWhiteSpace(request.CanonicalContactId) && _referenceGuard != null)
        {
            var contactCheck = await _referenceGuard.VerifyContactAsync(
                tenantId.Value,
                decryptedContactId.Value,
                ct
            );
            if (contactCheck.IsFailure)
            {
                return contactCheck.Error;
            }
            decryptedContactId = contactCheck.Value;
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
            ownerTeamId = decTeam.Value;
        }

        var utcNow = DateTime.UtcNow;
        var account = new CrmAccountContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            CanonicalContactId = decryptedContactId.Value,
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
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

        var contactSummary = await ResolveContactSummaryAsync(
            account.CanonicalContactId,
            request.OrganizationNameEn,
            request.OrganizationNameAr,
            ct
        );
        var accountRestrictedFields =
            _restrictedFieldsResolver is not null && !_currentUser.IsSystemProtectedUser
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.accounts", ct)
                : null;
        var dto = CrmAccountDtoMapper.MapToDto(
            account,
            _idEncryption,
            contactSummary,
            0,
            0,
            isReplay: false,
            restrictedFields: accountRestrictedFields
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
            contactSummary,
            0,
            0,
            isReplay: false
        );
    }
}
