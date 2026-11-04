using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.Contacts.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Contacts.Commands;

public sealed class CreateContactCommandHandler : IRequestHandler<CreateContactCommand, Result<CrmContactDto>>
{
    private const string OperationKey = "crm.contacts.create";

    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICrmPartyWriteFacade? _partyWriteFacade;
    private readonly ICrmIdempotencyStore? _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy? _visibilityPolicy;

    public CreateContactCommandHandler(
        ICrmContactPartyRefRepository contactRepository,
        ICrmAccountPartyRefRepository accountRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService partyReadService,
        ICrmIdempotencyStore? idempotencyStore = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null,
        ICrmPartyWriteFacade? partyWriteFacade = null)
    {
        _contactRepository = contactRepository;
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _partyReadService = partyReadService;
        _idempotencyStore = idempotencyStore;
        _visibilityPolicy = visibilityPolicy;
        _partyWriteFacade = partyWriteFacade;
    }

    public async Task<Result<CrmContactDto>> Handle(CreateContactCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
        if (_idempotencyStore is not null)
        {
            if (string.IsNullOrWhiteSpace(request.IdempotencyKey) ||
                request.IdempotencyKey.Trim().Length is < 8 or > 128)
            {
                return Error.Validation(
                    "CRM_IDEMPOTENCY_KEY_REQUIRED",
                    "A valid Idempotency-Key header (8-128 characters) is required.");
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(request.IdempotencyKey.Trim());
            payloadHash = IdempotencyFingerprint.ComputeFromFields(
                request.PersonPartyId,
                request.PrimaryAccountId,
                request.JobTitleSnapshot,
                request.DepartmentName,
                request.CommercialNotes,
                request.OwnerUserId,
                request.OwnerTeamId,
                request.FullNameEn,
                request.FullNameAr,
                request.Email,
                request.Phone);

            var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                tenantId.Value,
                OperationKey,
                keyHash,
                ct);

            if (existingReceipt is not null)
            {
                if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                {
                    return CrmIdempotencyHelper.PayloadMismatchError();
                }

                return await BuildReplayResponseAsync(existingReceipt, request, tenantId.Value, callerUserId.Value, ct);
            }
        }

        Guid? decryptedPersonId = null;
        if (!string.IsNullOrWhiteSpace(request.PersonPartyId))
        {
            decryptedPersonId = _idEncryption.TryDecrypt(request.PersonPartyId);
        }
        else if (!string.IsNullOrWhiteSpace(request.FullNameEn) && _partyWriteFacade != null)
        {
            var ensuredPersonId = await _partyWriteFacade.EnsurePersonPartyAsync(
                request.FullNameEn.Trim(),
                request.FullNameAr?.Trim(),
                ct);

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                await _partyWriteFacade.EnsureContactPointAsync(ensuredPersonId, "Email", request.Email.Trim(), true, ct);
            }

            if (!string.IsNullOrWhiteSpace(request.Phone))
            {
                await _partyWriteFacade.EnsureContactPointAsync(ensuredPersonId, "Phone", request.Phone.Trim(), true, ct);
            }

            decryptedPersonId = ensuredPersonId;
        }

        if (!decryptedPersonId.HasValue || decryptedPersonId.Value == Guid.Empty)
        {
            return Error.Validation("CRM_CONTACT_INVALID_PARTY", "A valid contact selection or contact full name is required.");
        }

        Guid? primaryAccountId = null;
        CrmAccountPartyRef? linkedAccountRef = null;
        if (!string.IsNullOrWhiteSpace(request.PrimaryAccountId))
        {
            var decAcc = _idEncryption.TryDecrypt(request.PrimaryAccountId);
            if (!decAcc.HasValue || decAcc.Value == Guid.Empty)
            {
                return Error.Validation("CRM_CONTACT_INVALID_ACCOUNT", "Invalid primary account identifier.");
            }

            var acc = await _accountRepository.GetByIdAsync(decAcc.Value, ct);
            if (acc == null || acc.TenantId != tenantId.Value || acc.IsDeleted)
            {
                return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "The specified primary account does not exist.");
            }
            primaryAccountId = decAcc.Value;
            linkedAccountRef = acc;
        }

        if (linkedAccountRef != null && _partyWriteFacade != null)
        {
            await _partyWriteFacade.EnsureRelationshipAsync(
                linkedAccountRef.PartyId,
                decryptedPersonId.Value,
                "PrimaryContact",
                ct);
        }

        var existing = await _contactRepository.GetByPersonPartyIdAsync(decryptedPersonId.Value, ct);
        if (existing != null && existing.TenantId == tenantId.Value && !existing.IsDeleted)
        {
            return Error.Conflict("CRM_CONTACT_ALREADY_EXISTS", "A commercial contact already exists for this person.");
        }

        var ownerUserId = callerUserId.Value;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (!decOwner.HasValue || decOwner.Value == Guid.Empty)
            {
                return Error.Validation("CRM_CONTACT_INVALID_OWNER", "Invalid owner user identifier.");
            }
            ownerUserId = decOwner.Value;
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decTeam.HasValue || decTeam.Value == Guid.Empty)
            {
                return Error.Validation("CRM_CONTACT_INVALID_TEAM", "Invalid owner team identifier.");
            }
            ownerTeamId = decTeam.Value;
        }

        var utcNow = DateTime.UtcNow;
        var contact = new CrmContactPartyRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PersonPartyId = decryptedPersonId.Value,
            PrimaryAccountId = primaryAccountId,
            JobTitleSnapshot = request.JobTitleSnapshot?.Trim(),
            DepartmentName = request.DepartmentName?.Trim(),
            CommercialNotes = request.CommercialNotes?.Trim(),
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            CreatedAt = utcNow,
            CreatedBy = callerUserId.Value
        };

        await _contactRepository.AddAsync(contact, ct);

        var dto = await MapContactToDtoAsync(contact, linkedAccountRef, request, isReplay: false, ct);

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
                ReplayCount = 0
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var (savedPrimary, winningReceipt, raceError) = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            keyHash,
            payloadHash,
            ct);

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(winningReceipt, request, tenantId.Value, callerUserId.Value, ct);
        }

        return await MapContactToDtoAsync(contact, linkedAccountRef, request, isReplay: false, ct);
    }

    private async Task<Result<CrmContactDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        CreateContactCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct)
    {
        if (receipt.TargetEntityId.HasValue)
        {
            var existingContact = await _contactRepository.GetByIdAsync(receipt.TargetEntityId.Value, ct);
            if (existingContact is null || existingContact.TenantId != tenantId || existingContact.IsDeleted)
            {
                return Error.NotFound("CRM_CONTACT_NOT_FOUND", "Contact not found.");
            }

            if (_visibilityPolicy is not null)
            {
                var canView = await _visibilityPolicy.CanViewRecordAsync(
                    existingContact,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    DateTime.UtcNow,
                    CRM.Domain.Enums.CrmGrantEntityType.Contact,
                    ct);
                if (!canView)
                {
                    return Error.NotFound("CRM_CONTACT_NOT_FOUND", "Contact not found.");
                }
            }

            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return await MapContactToDtoAsync(existingContact, null, request, isReplay: true, ct);
        }

        var snapshot = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmContactDto>(receipt.ResponsePayloadJson);
        if (snapshot is not null)
        {
            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return snapshot with { IsReplay = true };
        }

        return Error.NotFound("CRM_CONTACT_NOT_FOUND", "Contact not found.");
    }

    private async Task<CrmContactDto> MapContactToDtoAsync(
        CrmContactPartyRef contact,
        CrmAccountPartyRef? linkedAccountRef,
        CreateContactCommand request,
        bool isReplay,
        CancellationToken ct)
    {
        CrmPartyMaskedSummaryDto? personSummary = null;
        CrmPartyMaskedSummaryDto? accountSummary = null;
        string? email = request.Email?.Trim();
        string? phone = request.Phone?.Trim();
        try
        {
            personSummary = await _partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
            var contactPoints = await _partyReadService.GetPartyContactPointsAsync(contact.PersonPartyId, ct);
            email = contactPoints.FirstOrDefault(cp => cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase))?.Value ?? email;
            phone = contactPoints.FirstOrDefault(cp => cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase))?.Value ?? phone;

            if (contact.PrimaryAccountId.HasValue)
            {
                var acc = linkedAccountRef ?? await _accountRepository.GetByIdAsync(contact.PrimaryAccountId.Value, ct);
                if (acc != null)
                {
                    accountSummary = await _partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                }
            }
        }
        catch
        {
            // Graceful fallback
        }

        if (personSummary == null && !string.IsNullOrWhiteSpace(request.FullNameEn))
        {
            personSummary = new CrmPartyMaskedSummaryDto(
                contact.PersonPartyId,
                request.FullNameEn.Trim(),
                request.FullNameAr?.Trim(),
                "Person",
                true);
        }

        return CrmContactDtoMapper.MapToDto(contact, _idEncryption, personSummary, accountSummary, email, phone, isReplay);
    }
}
