using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Contacts;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// Handler for <see cref="CreateContactCommand"/> that provisions a CRM contact reference and links it to Contacts.
/// </summary>
public sealed partial class CreateContactCommandHandler
    : IRequestHandler<CreateContactCommand, Result<CrmContactDto>>
{
    private const string OperationKey = "crm.contacts.create";

    private readonly ICrmPersonContactRefRepository _contactRepository;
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

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateContactCommandHandler"/> class.
    /// </summary>
    public CreateContactCommandHandler(
        ICrmPersonContactRefRepository contactRepository,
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
        _contactRepository = contactRepository;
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

    /// <summary>
    /// Executes the contact creation workflow with Contacts integration and idempotency protection.
    /// </summary>
    public async Task<Result<CrmContactDto>> Handle(
        CreateContactCommand request,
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
            && !_currentUser.HasPermission("crm.contacts.create")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.contacts.create."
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
                request.PersonContactId,
                request.PrimaryAccountId,
                request.JobTitleSnapshot,
                request.DepartmentName,
                request.CommercialNotes,
                request.OwnerUserId,
                request.OwnerTeamId,
                request.FullNameEn,
                request.FullNameAr,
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

        var personResult = await ResolvePersonContactIdAsync(request, ct);
        if (!personResult.IsSuccess)
        {
            return personResult.Error;
        }
        var decryptedPersonId = personResult.Value;

        var accountResult = await ResolvePrimaryAccountAsync(
            request,
            tenantId.Value,
            decryptedPersonId,
            ct
        );
        if (!accountResult.IsSuccess)
        {
            return accountResult.Error;
        }
        var (primaryAccountId, linkedAccountRef) = accountResult.Value;

        var existing = await _contactRepository.GetByPersonContactIdAsync(decryptedPersonId, ct);
        if (existing != null && existing.TenantId == tenantId.Value && !existing.IsDeleted)
        {
            return Error.Conflict(
                "CRM_CONTACT_ALREADY_EXISTS",
                "A commercial contact already exists for this person."
            );
        }

        if (!string.IsNullOrWhiteSpace(request.PersonContactId) && _referenceGuard != null)
        {
            var personCheck = await _referenceGuard.VerifyContactAsync(
                tenantId.Value,
                decryptedPersonId,
                ct
            );
            if (personCheck.IsFailure)
            {
                return personCheck.Error;
            }
            decryptedPersonId = personCheck.Value;
        }

        var ownerResult = await ResolveOwnerContextAsync(
            request,
            tenantId.Value,
            callerUserId.Value,
            ct
        );
        if (!ownerResult.IsSuccess)
        {
            return ownerResult.Error;
        }
        var (ownerUserId, ownerTeamId) = ownerResult.Value;

        var utcNow = DateTime.UtcNow;
        var contact = new CrmPersonContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PersonContactId = decryptedPersonId,
            PrimaryAccountId = primaryAccountId,
            JobTitleSnapshot = request.JobTitleSnapshot?.Trim(),
            DepartmentName = request.DepartmentName?.Trim(),
            CommercialNotes = request.CommercialNotes?.Trim(),
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            CreatedAt = utcNow,
            CreatedBy = callerUserId.Value,
        };

        await _contactRepository.AddAsync(contact, ct);

        var dto = await MapContactToDtoAsync(
            contact,
            linkedAccountRef,
            request,
            isReplay: false,
            ct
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
                TargetEntityId = contact.Id,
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

        return await MapContactToDtoAsync(contact, linkedAccountRef, request, isReplay: false, ct);
    }
}
